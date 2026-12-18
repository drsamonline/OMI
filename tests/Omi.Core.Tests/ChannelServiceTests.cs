using FluentAssertions;
using NSubstitute;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.Native;
using Omi.Core.Services;

namespace Omi.Core.Tests;

public sealed class ChannelServiceTests : IDisposable
{
    private readonly string _tempClientDir = Path.Combine(Path.GetTempPath(), $"omi-c2r-tests-{Guid.NewGuid():N}");

    [Fact]
    public void GetReadsCurrentChannelFromRegistry()
    {
        IRegistryReader reader = CreateInstalledRegistry("MonthlyEnterprise", "55336b82-a18d-4dd6-b5f6-9e5095c314a6");
        ChannelService sut = CreateSut(reader, Substitute.For<IRegistryWriter>(), elevated: true, Substitute.For<IProcessRunner>());

        OperationResult res = sut.GetCurrentChannel();

        res.Success.Should().BeTrue();
        Assert.NotNull(res.Details);
        res.Details["ResolvedChannel"].Should().Be("MonthlyEnterprise");
        res.Details["UpdateChannelId"].Should().Be("55336b82-a18d-4dd6-b5f6-9e5095c314a6");
    }

    [Fact]
    public async Task SetAsyncWritesBothRegistryValuesTriggersUpdateAndVerifies()
    {
        Directory.CreateDirectory(_tempClientDir);
        string c2rExe = Path.Combine(_tempClientDir, "OfficeC2RClient.exe");
        await File.WriteAllBytesAsync(c2rExe, [0x4D, 0x5A]);

        string currentChannel = "MonthlyEnterprise";
        string currentId = "55336b82-a18d-4dd6-b5f6-9e5095c314a6";

        IRegistryReader reader = Substitute.For<IRegistryReader>();
        reader.KeyExists(PreflightService.ClickToRunConfigKey).Returns(true);
        reader.GetString(PreflightService.ClickToRunConfigKey, "ProductReleaseIds").Returns("O365ProPlusRetail");
        reader.GetString(PreflightService.ClickToRunConfigKey, "UpdateChannel").Returns(_ => currentChannel);
        reader.GetString(PreflightService.ClickToRunConfigKey, "UpdateChannelId").Returns(_ => currentId);

        IRegistryWriter writer = Substitute.For<IRegistryWriter>();
        writer.When(w => w.SetString(PreflightService.ClickToRunConfigKey, "UpdateChannel", Arg.Any<string>()))
            .Do(c => currentChannel = c.ArgAt<string>(2));
        writer.When(w => w.SetString(PreflightService.ClickToRunConfigKey, "UpdateChannelId", Arg.Any<string>()))
            .Do(c => currentId = c.ArgAt<string>(2));

        IProcessRunner runner = Substitute.For<IProcessRunner>();
        runner.RunAsync(c2rExe, Arg.Any<IReadOnlyList<string>>(), _tempClientDir, Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(0, "", ""));

        ChannelService sut = CreateSut(reader, writer, elevated: true, runner);
        OperationResult result = await sut.SetAsync(new ChannelRequest("CurrentPreview", ClientFolderOverride: _tempClientDir));

        result.Success.Should().BeTrue();
        result.ExitCode.Should().Be(ExitCode.Success);
        writer.Received(1).SetString(PreflightService.ClickToRunConfigKey, "UpdateChannel", "CurrentPreview");
        writer.Received(1).SetString(
            PreflightService.ClickToRunConfigKey,
            "UpdateChannelId",
            "64256afe-f5d9-4f86-8936-8840a6a4f5be");

        await runner.Received(1).RunAsync(
            c2rExe,
            Arg.Is<IReadOnlyList<string>>(a => a.Count == 2 && a[0] == "/update" && a[1] == "user"),
            _tempClientDir,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetAsyncFallsBackToChangesettingWhenUpdateUserFails()
    {
        Directory.CreateDirectory(_tempClientDir);
        string c2rExe = Path.Combine(_tempClientDir, "OfficeC2RClient.exe");
        await File.WriteAllBytesAsync(c2rExe, [0x4D, 0x5A]);

        string currentChannel = "Current";
        string currentId = "492350f6-3a01-4f97-b9c0-c7c6ddf67d60";

        IRegistryReader reader = Substitute.For<IRegistryReader>();
        reader.KeyExists(PreflightService.ClickToRunConfigKey).Returns(true);
        reader.GetString(PreflightService.ClickToRunConfigKey, "ProductReleaseIds").Returns("O365ProPlusRetail");
        reader.GetString(PreflightService.ClickToRunConfigKey, "UpdateChannel").Returns(_ => currentChannel);
        reader.GetString(PreflightService.ClickToRunConfigKey, "UpdateChannelId").Returns(_ => currentId);

        IRegistryWriter writer = Substitute.For<IRegistryWriter>();
        writer.When(w => w.SetString(PreflightService.ClickToRunConfigKey, "UpdateChannel", Arg.Any<string>()))
            .Do(c => currentChannel = c.ArgAt<string>(2));
        writer.When(w => w.SetString(PreflightService.ClickToRunConfigKey, "UpdateChannelId", Arg.Any<string>()))
            .Do(c => currentId = c.ArgAt<string>(2));

        IProcessRunner runner = Substitute.For<IProcessRunner>();
        runner.RunAsync(c2rExe, Arg.Is<IReadOnlyList<string>>(a => a[0] == "/update"), _tempClientDir, Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(1, "", "failed"));
        runner.RunAsync(c2rExe, Arg.Is<IReadOnlyList<string>>(a => a[0] == "/changesetting"), _tempClientDir, Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(0, "", ""));

        ChannelService sut = CreateSut(reader, writer, elevated: true, runner);
        OperationResult result = await sut.SetAsync(new ChannelRequest("SemiAnnual", ClientFolderOverride: _tempClientDir));

        result.Success.Should().BeTrue();
        Assert.NotNull(result.Details);
        result.Details["TriggerMode"].Should().Be("changesetting");
    }

    [Fact]
    public async Task SetAsyncWhenVerificationMismatchesReturnsVerificationMismatch()
    {
        IRegistryReader reader = CreateInstalledRegistry("Current", "492350f6-3a01-4f97-b9c0-c7c6ddf67d60");
        IRegistryWriter writer = Substitute.For<IRegistryWriter>();
        ChannelService sut = CreateSut(reader, writer, elevated: true, Substitute.For<IProcessRunner>());

        OperationResult res = await sut.SetAsync(new ChannelRequest("BetaChannel", TriggerUpdate: false));

        res.Success.Should().BeFalse();
        res.ExitCode.Should().Be(ExitCode.VerificationMismatch);
    }

    [Fact]
    public async Task SetAsyncValidatesUnknownChannelMissingOfficeAndElevation()
    {
        IRegistryReader emptyRegistry = Substitute.For<IRegistryReader>();
        ChannelService missingSut = CreateSut(emptyRegistry, Substitute.For<IRegistryWriter>(), elevated: true, Substitute.For<IProcessRunner>());

        (await missingSut.SetAsync(new ChannelRequest("NotAChannel"))).ExitCode.Should().Be(ExitCode.BadArgs);
        (await missingSut.SetAsync(new ChannelRequest("Current"))).ExitCode.Should().Be(ExitCode.OfficeNotInstalled);

        IRegistryReader installedRegistry = CreateInstalledRegistry("Current", "492350f6-3a01-4f97-b9c0-c7c6ddf67d60");
        ChannelService nonElevatedSut = CreateSut(installedRegistry, Substitute.For<IRegistryWriter>(), elevated: false, Substitute.For<IProcessRunner>());
        (await nonElevatedSut.SetAsync(new ChannelRequest("MonthlyEnterprise"))).ExitCode.Should().Be(ExitCode.ElevationRequired);
    }

    [Fact]
    public async Task SetAsyncWithDryRunValidatesWithoutMutatingRegistryOrInvokingClient()
    {
        IRegistryReader reader = CreateInstalledRegistry("Current", "492350f6-3a01-4f97-b9c0-c7c6ddf67d60");
        IRegistryWriter writer = Substitute.For<IRegistryWriter>();
        IProcessRunner runner = Substitute.For<IProcessRunner>();
        ChannelService sut = CreateSut(reader, writer, elevated: false, runner);

        OperationResult res = await sut.SetAsync(new ChannelRequest("MonthlyEnterprise", TriggerUpdate: false, DryRun: true));

        res.Success.Should().BeTrue();
        res.Details.Should().NotBeNull();
        res.Details!["DryRun"].Should().Be("true");
        res.Details["UpdateChannel"].Should().Be("MonthlyEnterprise");
        writer.DidNotReceive().SetString(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
        await runner.DidNotReceive().RunAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateAsyncTriggersOfficeC2RClientWithOptionsAndDetectsVersion()
    {
        Directory.CreateDirectory(_tempClientDir);
        string c2rExe = Path.Combine(_tempClientDir, "OfficeC2RClient.exe");
        await File.WriteAllBytesAsync(c2rExe, [0x4D, 0x5A]);

        string version = "16.0.17928.20114";
        IRegistryReader reader = CreateInstalledRegistry("Current", "492350f6-3a01-4f97-b9c0-c7c6ddf67d60");
        reader.GetString(PreflightService.ClickToRunConfigKey, "VersionToReport").Returns(_ => version);

        IProcessRunner runner = Substitute.For<IProcessRunner>();
        runner.RunAsync(c2rExe, Arg.Any<IReadOnlyList<string>>(), _tempClientDir, Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                version = "16.0.18526.20168";
                return new ProcessRunResult(0, "", "");
            });

        ChannelService sut = CreateSut(reader, Substitute.For<IRegistryWriter>(), elevated: true, runner);
        OperationResult res = await sut.UpdateAsync(new UpdateRequest(
            TargetVersion: "16.0.18526.20168",
            Silent: true,
            ForceShutdown: true,
            ClientFolderOverride: _tempClientDir));

        res.Success.Should().BeTrue();
        res.Details.Should().NotBeNull();
        res.Details!["PreviousVersion"].Should().Be("16.0.17928.20114");
        res.Details["CurrentVersion"].Should().Be("16.0.18526.20168");
        await runner.Received(1).RunAsync(
            c2rExe,
            Arg.Is<IReadOnlyList<string>>(a =>
                a.Count == 5
                && a[0] == "/update"
                && a[1] == "user"
                && a[2] == "displaylevel=false"
                && a[3] == "forceappshutdown=true"
                && a[4] == "updatetoversion=16.0.18526.20168"),
            _tempClientDir,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateAsyncHandlesDryRunBadVersionMissingClientAndErrors()
    {
        IRegistryReader emptyRegistry = Substitute.For<IRegistryReader>();
        ChannelService missingSut = CreateSut(emptyRegistry, Substitute.For<IRegistryWriter>(), elevated: true, Substitute.For<IProcessRunner>());
        (await missingSut.UpdateAsync(new UpdateRequest())).ExitCode.Should().Be(ExitCode.OfficeNotInstalled);
        (await missingSut.UpdateAsync(new UpdateRequest(TargetVersion: "not-a-version"))).ExitCode.Should().Be(ExitCode.BadArgs);

        IRegistryReader installedRegistry = CreateInstalledRegistry("Current", "492350f6-3a01-4f97-b9c0-c7c6ddf67d60");
        installedRegistry.GetString(PreflightService.ClickToRunConfigKey, "VersionToReport").Returns("16.0.17928.20114");

        ChannelService drySut = CreateSut(installedRegistry, Substitute.For<IRegistryWriter>(), elevated: false, Substitute.For<IProcessRunner>());
        OperationResult dry = await drySut.UpdateAsync(new UpdateRequest(TargetVersion: "16.0.18526.20168", DryRun: true));
        dry.Success.Should().BeTrue();
        dry.Details!["CommandLine"].Should().Contain("updatetoversion=16.0.18526.20168");

        (await drySut.UpdateAsync(new UpdateRequest())).ExitCode.Should().Be(ExitCode.ElevationRequired);

        ChannelService noClientSut = CreateSut(installedRegistry, Substitute.For<IRegistryWriter>(), elevated: true, Substitute.For<IProcessRunner>());
        (await noClientSut.UpdateAsync(new UpdateRequest(ClientFolderOverride: _tempClientDir))).ExitCode.Should().Be(ExitCode.PreflightFailed);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempClientDir))
        {
            Directory.Delete(_tempClientDir, recursive: true);
        }
    }

    private static IRegistryReader CreateInstalledRegistry(string channel, string channelId)
    {
        IRegistryReader reader = Substitute.For<IRegistryReader>();
        reader.KeyExists(PreflightService.ClickToRunConfigKey).Returns(true);
        reader.GetString(PreflightService.ClickToRunConfigKey, "ProductReleaseIds").Returns("O365ProPlusRetail");
        reader.GetString(PreflightService.ClickToRunConfigKey, "UpdateChannel").Returns(channel);
        reader.GetString(PreflightService.ClickToRunConfigKey, "UpdateChannelId").Returns(channelId);
        return reader;
    }

    private static ChannelService CreateSut(
        IRegistryReader reader,
        IRegistryWriter writer,
        bool elevated,
        IProcessRunner runner)
    {
        IEnvironmentProbe env = Substitute.For<IEnvironmentProbe>();
        env.IsElevated().Returns(elevated);
        return new ChannelService(
            reader,
            writer,
            env,
            runner,
            new DetectService(reader),
            Substitute.For<ILogService>());
    }
}
