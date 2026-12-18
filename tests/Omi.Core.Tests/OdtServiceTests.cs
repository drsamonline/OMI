using System.Net;
using FluentAssertions;
using NSubstitute;
using Omi.Core.Configuration;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.Native;
using Omi.Core.Services;

namespace Omi.Core.Tests;

public sealed class OdtServiceTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"omi-odt-tests-{Guid.NewGuid():N}");

    [Fact]
    public async Task RunDownloadAsyncWithExistingSetupWritesXmlAndInvokesDownloadVerb()
    {
        Directory.CreateDirectory(_tempRoot);
        string setupPath = Path.Combine(_tempRoot, "setup.exe");
        await File.WriteAllBytesAsync(setupPath, [0x4D, 0x5A, 0x90, 0x00]);

        IProcessRunner runner = Substitute.For<IProcessRunner>();
        runner.RunAsync(
                setupPath,
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(0, "ok", ""));

        IOmiHttpClientFactory httpFactory = Substitute.For<IOmiHttpClientFactory>();
        ILogService log = Substitute.For<ILogService>();

        OdtService sut = new(runner, httpFactory, log, _tempRoot, _tempRoot);
        ConfigurationModel model = PresetService.Expand(PresetService.BarebonesPresetName);

        OperationResult result = await sut.RunDownloadAsync(model, explicitSetupPath: setupPath);

        result.Success.Should().BeTrue();
        result.ExitCode.Should().Be(ExitCode.Success);
        Assert.NotNull(result.Details);
        string xmlPath = result.Details["ConfigXmlPath"];
        File.Exists(xmlPath).Should().BeTrue();
        string writtenXml = await File.ReadAllTextAsync(xmlPath);
        writtenXml.Should().Be(OdtXmlSerializer.Serialize(model));

        await runner.Received(1).RunAsync(
            setupPath,
            Arg.Is<IReadOnlyList<string>>(args => args.Count == 2 && args[0] == "/download" && args[1] == xmlPath),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RunConfigureAsyncWhenOdtExitsNonZeroReturnsOdtFailed()
    {
        Directory.CreateDirectory(_tempRoot);
        string setupPath = Path.Combine(_tempRoot, "setup.exe");
        await File.WriteAllBytesAsync(setupPath, [0x4D, 0x5A]);

        IProcessRunner runner = Substitute.For<IProcessRunner>();
        runner.RunAsync(
                setupPath,
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(17002, "", "install error"));

        IOmiHttpClientFactory httpFactory = Substitute.For<IOmiHttpClientFactory>();
        ILogService log = Substitute.For<ILogService>();

        OdtService sut = new(runner, httpFactory, log, _tempRoot, _tempRoot);
        OperationResult result = await sut.RunConfigureAsync(new ConfigurationModel(), explicitSetupPath: setupPath);

        result.Success.Should().BeFalse();
        result.ExitCode.Should().Be(ExitCode.OdtFailed);
        Assert.NotNull(result.Details);
        result.Details["ProcessExitCode"].Should().Be("17002");
    }

    [Fact]
    public async Task EnsureOdtSetupAsyncDownloadsFromOfficialCdnWhenNotCached()
    {
        Directory.CreateDirectory(_tempRoot);
        IProcessRunner runner = Substitute.For<IProcessRunner>();
        ILogService log = Substitute.For<ILogService>();

        Uri? requestedUri = null;
        using StubHttpHandler handler = new(req =>
        {
            requestedUri = req.RequestUri;
            HttpResponseMessage resp = new(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([0x4D, 0x5A, 0x01, 0x02])
            };
            return Task.FromResult(resp);
        });

        IOmiHttpClientFactory httpFactory = Substitute.For<IOmiHttpClientFactory>();
        httpFactory.CreateClient(Arg.Any<string?>(), Arg.Any<TimeSpan?>())
            .Returns(_ => new HttpClient(handler, disposeHandler: false));

        OdtService sut = new(runner, httpFactory, log, _tempRoot, _tempRoot);
        OperationResult result = await sut.EnsureOdtSetupAsync();

        result.Success.Should().BeTrue();
        requestedUri.Should().Be(new Uri(OdtService.OfficialOdtSetupUrl));
        Assert.NotNull(result.Details);
        File.Exists(result.Details["SetupExePath"]).Should().BeTrue();
    }

    [Fact]
    public async Task EnsureOdtSetupAsyncWhenCdnReturnsErrorReturnsNetworkFailure()
    {
        Directory.CreateDirectory(_tempRoot);
        IProcessRunner runner = Substitute.For<IProcessRunner>();
        ILogService log = Substitute.For<ILogService>();

        using StubHttpHandler handler = new(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        IOmiHttpClientFactory httpFactory = Substitute.For<IOmiHttpClientFactory>();
        httpFactory.CreateClient(Arg.Any<string?>(), Arg.Any<TimeSpan?>())
            .Returns(_ => new HttpClient(handler, disposeHandler: false));

        OdtService sut = new(runner, httpFactory, log, _tempRoot, _tempRoot);
        OperationResult result = await sut.EnsureOdtSetupAsync();

        result.Success.Should().BeFalse();
        result.ExitCode.Should().Be(ExitCode.NetworkFailure);
    }

    [Fact]
    public async Task EnsureOdtSetupAsyncWithMissingExplicitPathReturnsBadArgs()
    {
        Directory.CreateDirectory(_tempRoot);
        OdtService sut = new(
            Substitute.For<IProcessRunner>(),
            Substitute.For<IOmiHttpClientFactory>(),
            Substitute.For<ILogService>(),
            _tempRoot,
            _tempRoot);

        OperationResult result = await sut.EnsureOdtSetupAsync(Path.Combine(_tempRoot, "missing.exe"));

        result.Success.Should().BeFalse();
        result.ExitCode.Should().Be(ExitCode.BadArgs);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private sealed class StubHttpHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return responder(request);
        }
    }
}
