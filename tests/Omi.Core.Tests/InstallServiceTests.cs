using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using FluentAssertions;
using NSubstitute;
using Omi.Core.Configuration;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.Native;
using Omi.Core.Services;
using Omi.Core.StateMachine;

namespace Omi.Core.Tests;

public sealed class InstallServiceTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"omi-inst-tests-{Guid.NewGuid():N}");

    [Fact]
    public async Task ExecuteAsyncFullFlowTransitionsThroughAllStatesAndEmitsProgress()
    {
        IPreflightService preflight = Substitute.For<IPreflightService>();
        preflight.DetectExistingInstall().Returns(
            new ExistingOfficeInstall(false, null, null, null, null, null, null),
            new ExistingOfficeInstall(true, "O365ProPlusRetail", "MonthlyEnterprise", null, "64", "16.0.1", null));
        preflight.RunAsync(Arg.Any<PreflightRequest>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("ok"));

        IOdtService odt = Substitute.For<IOdtService>();
        odt.RunDownloadAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("downloaded"));
        odt.RunConfigureAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("installed"));

        IInstallOptimizer optimizer = Substitute.For<IInstallOptimizer>();
        optimizer.ApplyAsync(OptimizationMode.Standard, Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("optimized"));

        CheckpointStore checkpoints = new(Path.Combine(_tempRoot, "state"));
        ILogService log = Substitute.For<ILogService>();
        IDownloadService downloader = Substitute.For<IDownloadService>();

        InstallService sut = new(preflight, downloader, odt, checkpoints, log, optimizer);
        InstallRequest request = new(
            Configuration: PresetService.Expand(PresetService.BarebonesPresetName),
            OperationId: "op-full-flow",
            Optimize: OptimizationMode.Standard);

        List<ProgressEvent> events = [];
        Progress<ProgressEvent> progress = new(e => events.Add(e));

        OperationResult result = await sut.ExecuteAsync(request, progress);
        await Task.Delay(50);

        result.Success.Should().BeTrue();
        result.ExitCode.Should().Be(ExitCode.Success);
        events.Select(e => e.Step).Should().ContainInOrder(
            "detect", "preflight", "plan", "download", "install", "optimize", "verify", "done");

        await odt.Received(1).RunDownloadAsync(Arg.Any<ConfigurationModel>(), null, null, Arg.Any<CancellationToken>());
        await odt.Received(1).RunConfigureAsync(Arg.Any<ConfigurationModel>(), null, null, Arg.Any<CancellationToken>());
        await optimizer.Received(1).ApplyAsync(OptimizationMode.Standard, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsyncKilledMidDownloadResumesWithoutRedownloadingCompletedChunks()
    {
        byte[] payload = CreatePayload(16_384); // 4 x 4096-byte chunks
        string sha256 = Convert.ToHexString(SHA256.HashData(payload));
        Uri uri = new("https://officecdn.microsoft.com/pr/test/office.cab");
        string cacheDir = Path.Combine(_tempRoot, "cache");
        CheckpointStore checkpoints = new(Path.Combine(_tempRoot, "state"));
        ILogService log = Substitute.For<ILogService>();

        bool installed = false;
        IPreflightService preflight = Substitute.For<IPreflightService>();
        preflight.DetectExistingInstall().Returns(_ =>
            installed
                ? new ExistingOfficeInstall(true, "O365ProPlusRetail", "MonthlyEnterprise", null, "64", "16.0.1", null)
                : new ExistingOfficeInstall(false, null, null, null, null, null, null));
        preflight.RunAsync(Arg.Any<PreflightRequest>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("ok"));

        IOdtService odt = Substitute.For<IOdtService>();
        odt.RunConfigureAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                installed = true;
                return OperationResult.Ok("installed");
            });

        // First run: fail on the 3rd chunk (after chunks 0 & 1 complete, simulating crash mid-download).
        using RangeHandler failingHandler = new(payload, failAfterRangeCount: 3);
        using DownloadService dl1 = new(CreateHttpFactory(failingHandler), log);
        InstallService run1 = new(preflight, dl1, odt, checkpoints, log);

        InstallRequest request = new(
            Configuration: PresetService.Expand(PresetService.BarebonesPresetName),
            OperationId: "op-resume-dl",
            CacheDirectory: cacheDir,
            Optimize: OptimizationMode.None,
            ManifestFiles: [new DownloadFileEntry(uri, "office.cab", payload.Length, sha256)],
            DownloadMaxConcurrency: 1,
            DownloadChunkSizeBytes: 4096);

        OperationResult firstResult = await run1.ExecuteAsync(request);
        firstResult.Success.Should().BeFalse();
        firstResult.ExitCode.Should().Be(ExitCode.NetworkFailure);

        OperationContext? midCheckpoint = await checkpoints.LoadAsync("op-resume-dl");
        Assert.NotNull(midCheckpoint);
        midCheckpoint.IsStepCompleted(OperationState.Plan).Should().BeTrue();
        midCheckpoint.IsStepCompleted(OperationState.Download).Should().BeFalse();

        await odt.DidNotReceive().RunConfigureAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());

        // Second run: only chunks 2 & 3 remain (chunks 0 & 1 are NOT re-downloaded).
        using RangeHandler resumeHandler = new(payload);
        using DownloadService dl2 = new(CreateHttpFactory(resumeHandler), log);
        InstallService run2 = new(preflight, dl2, odt, checkpoints, log);

        OperationResult secondResult = await run2.ExecuteAsync(request);
        secondResult.Success.Should().BeTrue();
        secondResult.ExitCode.Should().Be(ExitCode.Success);
        resumeHandler.RequestedRanges.Should().HaveCount(2);
        resumeHandler.RequestedRanges.Should().BeEquivalentTo([(8192L, 12287L), (12288L, 16383L)]);
    }

    [Fact]
    public async Task ExecuteAsyncWithCompletedDownloadCheckpointSkipsDownloadCompletely()
    {
        CheckpointStore checkpoints = new(Path.Combine(_tempRoot, "state"));
        OperationContext preSaved = new()
        {
            OperationId = "op-skip-dl",
            OperationType = "install"
        };
        preSaved.MarkStepCompleted(OperationState.Detect);
        preSaved.MarkStepCompleted(OperationState.Preflight);
        preSaved.MarkStepCompleted(OperationState.Plan);
        preSaved.MarkStepCompleted(OperationState.Download);
        await checkpoints.SaveAsync(preSaved);

        IPreflightService preflight = Substitute.For<IPreflightService>();
        preflight.DetectExistingInstall().Returns(
            new ExistingOfficeInstall(true, "O365ProPlusRetail", "MonthlyEnterprise", null, "64", "16.0.1", null));

        IDownloadService downloader = Substitute.For<IDownloadService>();
        IOdtService odt = Substitute.For<IOdtService>();
        odt.RunConfigureAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("installed"));

        InstallService sut = new(preflight, downloader, odt, checkpoints, Substitute.For<ILogService>());
        OperationResult result = await sut.ExecuteAsync(new InstallRequest(
            Configuration: new ConfigurationModel(),
            OperationId: "op-skip-dl",
            Optimize: OptimizationMode.None));

        result.Success.Should().BeTrue();
        await downloader.DidNotReceive().DownloadAsync(Arg.Any<DownloadRequest>(), Arg.Any<IProgress<DownloadProgress>?>(), Arg.Any<CancellationToken>());
        await odt.DidNotReceive().RunDownloadAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await odt.Received(1).RunConfigureAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsyncDownloadOnlyFromCacheAndDryRunBehavePerSpec()
    {
        CheckpointStore checkpoints = new(Path.Combine(_tempRoot, "state"));
        IPreflightService preflight = Substitute.For<IPreflightService>();
        preflight.DetectExistingInstall().Returns(
            new ExistingOfficeInstall(true, "O365ProPlusRetail", "MonthlyEnterprise", null, "64", "16.0.1", null));
        preflight.RunAsync(Arg.Any<PreflightRequest>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("ok"));

        IOdtService odt = Substitute.For<IOdtService>();
        odt.RunDownloadAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("downloaded"));
        odt.RunConfigureAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("installed"));

        InstallService sut = new(preflight, Substitute.For<IDownloadService>(), odt, checkpoints, Substitute.For<ILogService>());

        // DryRun: stops after Plan.
        OperationResult dry = await sut.ExecuteAsync(new InstallRequest(new ConfigurationModel(), OperationId: "op-dry", DryRun: true));
        dry.Success.Should().BeTrue();
        await odt.DidNotReceive().RunDownloadAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await odt.DidNotReceive().RunConfigureAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());

        // DownloadOnly: skips Install.
        OperationResult dlOnly = await sut.ExecuteAsync(new InstallRequest(new ConfigurationModel(), OperationId: "op-dlonly", DownloadOnly: true));
        dlOnly.Success.Should().BeTrue();
        await odt.Received(1).RunDownloadAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await odt.DidNotReceive().RunConfigureAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());

        // FromCacheDirectory: skips Download and passes SourcePath to RunConfigureAsync.
        OperationResult cached = await sut.ExecuteAsync(new InstallRequest(
            new ConfigurationModel(),
            OperationId: "op-fromcache",
            FromCacheDirectory: @"D:\OfficeCache",
            Optimize: OptimizationMode.None));
        cached.Success.Should().BeTrue();
        await odt.Received(1).RunConfigureAsync(
            Arg.Is<ConfigurationModel>(m => m.SourcePath == @"D:\OfficeCache"),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsyncWhenVerifySeesNoOfficeReturnsVerificationMismatch()
    {
        CheckpointStore checkpoints = new(Path.Combine(_tempRoot, "state"));
        IPreflightService preflight = Substitute.For<IPreflightService>();
        preflight.DetectExistingInstall().Returns(
            new ExistingOfficeInstall(false, null, null, null, null, null, null));
        preflight.RunAsync(Arg.Any<PreflightRequest>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("ok"));

        IOdtService odt = Substitute.For<IOdtService>();
        odt.RunConfigureAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("configured"));

        InstallService sut = new(preflight, Substitute.For<IDownloadService>(), odt, checkpoints, Substitute.For<ILogService>());
        OperationResult result = await sut.ExecuteAsync(new InstallRequest(
            new ConfigurationModel(),
            OperationId: "op-verify-fail",
            FromCacheDirectory: @"D:\Cache",
            Optimize: OptimizationMode.None));

        result.Success.Should().BeFalse();
        result.ExitCode.Should().Be(ExitCode.VerificationMismatch);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static IOmiHttpClientFactory CreateHttpFactory(HttpMessageHandler handler)
    {
        IOmiHttpClientFactory factory = Substitute.For<IOmiHttpClientFactory>();
        factory.CreateClient(Arg.Any<string?>(), Arg.Any<TimeSpan?>())
            .Returns(_ => new HttpClient(handler, disposeHandler: false));
        return factory;
    }

    [Fact]
    public async Task ExecuteAsyncPreservesRemoveMsiAndTargetVersionInPlannedConfiguration()
    {
        IPreflightService preflight = Substitute.For<IPreflightService>();
        preflight.DetectExistingInstall().Returns(
            new ExistingOfficeInstall(false, null, null, null, null, null, null),
            new ExistingOfficeInstall(true, "O365ProPlusRetail", "MonthlyEnterprise", null, "64", "16.0.17928.20156", null));
        preflight.RunAsync(Arg.Any<PreflightRequest>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("ok"));

        ConfigurationModel? configuredModel = null;
        IOdtService odt = Substitute.For<IOdtService>();
        odt.RunConfigureAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                configuredModel = call.ArgAt<ConfigurationModel>(0);
                return OperationResult.Ok("installed");
            });

        ConfigurationModel model = PresetService.Expand(PresetService.BarebonesPresetName);
        model.RemoveMsi = true;
        model.TargetVersion = "16.0.17928.20156";

        InstallService sut = new(
            preflight,
            Substitute.For<IDownloadService>(),
            odt,
            new CheckpointStore(Path.Combine(_tempRoot, "state-flags")),
            Substitute.For<ILogService>());

        OperationResult result = await sut.ExecuteAsync(new InstallRequest(
            Configuration: model,
            FromCacheDirectory: _tempRoot,
            Optimize: OptimizationMode.None));

        result.Success.Should().BeTrue();
        configuredModel.Should().NotBeNull();
        configuredModel!.RemoveMsi.Should().BeTrue();
        configuredModel.TargetVersion.Should().Be("16.0.17928.20156");
        result.Details!["PlannedConfigurationXml"].Should().Contain("<RemoveMSI />");
        result.Details["PlannedConfigurationXml"].Should().Contain("Version=\"16.0.17928.20156\"");
    }

    private static byte[] CreatePayload(int length)
    {
        byte[] data = new byte[length];
        for (int i = 0; i < length; i++)
        {
            data[i] = (byte)(i % 251);
        }

        return data;
    }

    private sealed class RangeHandler(byte[] data, int? failAfterRangeCount = null) : HttpMessageHandler
    {
        private int _count;

        public ConcurrentBag<(long From, long To)> RequestedRanges { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Head)
            {
                HttpResponseMessage head = new(HttpStatusCode.OK);
                head.Headers.AcceptRanges.Add("bytes");
                head.Content = new ByteArrayContent([]);
                head.Content.Headers.ContentLength = data.Length;
                return Task.FromResult(head);
            }

            RangeItemHeaderValue? range = request.Headers.Range?.Ranges.FirstOrDefault();
            if (range is not null && range.From.HasValue && range.To.HasValue)
            {
                int current = Interlocked.Increment(ref _count);
                if (failAfterRangeCount.HasValue && current >= failAfterRangeCount.Value)
                {
                    throw new HttpRequestException("Simulated crash mid-download.");
                }

                long from = range.From.Value;
                long to = Math.Min(range.To.Value, data.Length - 1);
                int len = checked((int)(to - from + 1));
                RequestedRanges.Add((from, to));

                byte[] slice = new byte[len];
                Buffer.BlockCopy(data, checked((int)from), slice, 0, len);
                HttpResponseMessage partial = new(HttpStatusCode.PartialContent)
                {
                    Content = new ByteArrayContent(slice)
                };
                partial.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, to, data.Length);
                partial.Content.Headers.ContentLength = len;
                return Task.FromResult(partial);
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(data)
            });
        }
    }
}
