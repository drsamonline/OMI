using System.Net;
using FluentAssertions;
using NSubstitute;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.Native;
using Omi.Core.Services;

namespace Omi.Core.Tests;

public sealed class PreflightServiceTests
{
    private readonly IRegistryReader _registry = Substitute.For<IRegistryReader>();
    private readonly IEnvironmentProbe _env = Substitute.For<IEnvironmentProbe>();
    private readonly IOmiHttpClientFactory _http = Substitute.For<IOmiHttpClientFactory>();
    private readonly ILogService _log = Substitute.For<ILogService>();

    [Fact]
    public void DetectExistingInstallReadsClickToRunConfigurationFromRegistry()
    {
        _registry.KeyExists(PreflightService.ClickToRunConfigKey).Returns(true);
        _registry.GetString(PreflightService.ClickToRunConfigKey, "ProductReleaseIds").Returns("O365ProPlusRetail");
        _registry.GetString(PreflightService.ClickToRunConfigKey, "VersionToReport").Returns("16.0.17928.20156");
        _registry.GetString(PreflightService.ClickToRunConfigKey, "UpdateChannelId").Returns("55336b82-a18d-4dd6-b5f6-9e5095c314a6");
        _registry.GetString(PreflightService.ClickToRunConfigKey, "Platform").Returns("x64");
        _registry.GetString(PreflightService.ClickToRunConfigKey, "ClientFolder").Returns(@"C:\Program Files\Common Files\Microsoft Shared\ClickToRun");

        PreflightService sut = new(_registry, _env, _http, _log);
        ExistingOfficeInstall existing = sut.DetectExistingInstall();

        existing.IsInstalled.Should().BeTrue();
        existing.ProductReleaseIds.Should().Be("O365ProPlusRetail");
        existing.Channel.Should().Be("MonthlyEnterprise");
        existing.Arch.Should().Be("64");
        existing.Version.Should().Be("16.0.17928.20156");
    }

    [Fact]
    public async Task RunAsyncWhenNotElevatedAndElevationRequiredReturnsElevationRequired()
    {
        _env.IsElevated().Returns(false);
        _env.GetRunningProcessNames().Returns([]);

        PreflightService sut = new(_registry, _env, _http, _log);
        OperationResult result = await sut.RunAsync(new PreflightRequest(RequireElevation: true));

        result.Success.Should().BeFalse();
        result.ExitCode.Should().Be(ExitCode.ElevationRequired);
    }

    [Fact]
    public async Task RunAsyncWhenOfficeProcessRunningReturnsPreflightFailed()
    {
        _env.IsElevated().Returns(true);
        _env.GetRunningProcessNames().Returns(["explorer", "WINWORD", "EXCEL"]);

        PreflightService sut = new(_registry, _env, _http, _log);
        PreflightReport report = await sut.EvaluateAsync(new PreflightRequest(BlockIfOfficeRunning: true));
        OperationResult result = await sut.RunAsync(new PreflightRequest(BlockIfOfficeRunning: true));

        report.RunningOfficeProcesses.Should().Equal("EXCEL", "WINWORD");
        result.Success.Should().BeFalse();
        result.ExitCode.Should().Be(ExitCode.PreflightFailed);
    }

    [Fact]
    public async Task EvaluateAsyncDetectsArchMismatchAndInsufficientDiskSpace()
    {
        _registry.KeyExists(PreflightService.ClickToRunConfigKey).Returns(true);
        _registry.GetString(PreflightService.ClickToRunConfigKey, "ProductReleaseIds").Returns("ProPlus2021Retail");
        _registry.GetString(PreflightService.ClickToRunConfigKey, "Platform").Returns("x86");

        _env.IsElevated().Returns(true);
        _env.GetRunningProcessNames().Returns([]);
        _env.GetAvailableFreeBytes("C:\\").Returns(512_000_000L);

        PreflightService sut = new(_registry, _env, _http, _log);
        PreflightRequest request = new(
            TargetArch: "64",
            TargetDriveRoot: "C:\\",
            RequiredFreeBytes: 4_000_000_000L,
            RequireElevation: true);

        PreflightReport report = await sut.EvaluateAsync(request);
        OperationResult result = await sut.RunAsync(request);

        report.ArchMismatch.Should().BeTrue();
        report.Warnings.Should().ContainSingle(w => w.Contains("differs from existing", StringComparison.Ordinal));
        report.HasSufficientDiskSpace.Should().BeFalse();
        result.Success.Should().BeFalse();
        result.ExitCode.Should().Be(ExitCode.PreflightFailed);
    }

    [Fact]
    public async Task RunAsyncProbesCdnWithEnvironmentProxyFallback()
    {
        _env.IsElevated().Returns(true);
        _env.GetRunningProcessNames().Returns([]);
        _env.GetEnvironmentVariable("HTTPS_PROXY").Returns("http://127.0.0.1:8888");

        using StubHttpHandler handler = new(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        string? capturedProxy = null;
        _http.CreateClient(Arg.Any<string?>(), Arg.Any<TimeSpan?>())
            .Returns(call =>
            {
                capturedProxy = call.ArgAt<string?>(0);
                return new HttpClient(handler, disposeHandler: false);
            });

        PreflightService sut = new(_registry, _env, _http, _log);
        OperationResult result = await sut.RunAsync(new PreflightRequest(CheckNetwork: true));

        result.Success.Should().BeTrue();
        result.ExitCode.Should().Be(ExitCode.Success);
        capturedProxy.Should().Be("http://127.0.0.1:8888");
    }

    [Fact]
    public async Task RunAsyncWhenCdnUnreachableReturnsNetworkFailure()
    {
        _env.IsElevated().Returns(true);
        _env.GetRunningProcessNames().Returns([]);

        using StubHttpHandler handler = new(_ => throw new HttpRequestException("dns failure"));
        _http.CreateClient(Arg.Any<string?>(), Arg.Any<TimeSpan?>())
            .Returns(_ => new HttpClient(handler, disposeHandler: false));

        PreflightService sut = new(_registry, _env, _http, _log);
        OperationResult result = await sut.RunAsync(new PreflightRequest(CheckNetwork: true));

        result.Success.Should().BeFalse();
        result.ExitCode.Should().Be(ExitCode.NetworkFailure);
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
