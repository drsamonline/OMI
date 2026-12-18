using System.Text.Json;
using FluentAssertions;
using NSubstitute;
using Omi.Cli;
using Omi.Cli.Commands;
using Omi.Core.Configuration;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.Native;
using Omi.Core.Services;
using Omi.Core.StateMachine;

namespace Omi.Cli.Tests;

public sealed class CommandTests
{
    [Fact]
    public async Task DetectCommandReturnsJsonAndServiceExitCode()
    {
        OmiCliServices services = CreateMockServices();
        services.Detect.GetStatus().Returns(OperationResult.Ok("Found Office", new Dictionary<string, string>
        {
            ["Channel"] = "MonthlyEnterprise"
        }));

        (int code, string stdout, string _) = await InvokeAsync(["detect", "--json"], services);

        code.Should().Be(0);
        using JsonDocument doc = JsonDocument.Parse(stdout);
        doc.RootElement.GetProperty("success").GetBoolean().Should().BeTrue();
        doc.RootElement.GetProperty("exitCode").GetInt32().Should().Be(0);
        doc.RootElement.GetProperty("details").GetProperty("Channel").GetString().Should().Be("MonthlyEnterprise");
    }

    [Theory]
    [InlineData("products", "O365ProPlusRetail")]
    [InlineData("channels", "PerpetualVL2024")]
    [InlineData("exclude-apps", "Teams")]
    [InlineData("presets", "barebones")]
    public async Task ListCommandWithJsonEmitsCatalogEntries(string kind, string expectedToken)
    {
        OmiCliServices services = CreateMockServices();

        (int code, string stdout, string _) = await InvokeAsync(["list", kind, "--json"], services);

        code.Should().Be(0);
        stdout.Should().Contain(expectedToken);
        using JsonDocument _ = JsonDocument.Parse(stdout);
    }

    [Fact]
    public async Task InstallCommandTranslatesFlagsAndPresetToInstallRequest()
    {
        OmiCliServices services = CreateMockServices();
        InstallRequest? captured = null;
        services.Install.ExecuteAsync(Arg.Any<InstallRequest>(), Arg.Any<IProgress<ProgressEvent>?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                captured = call.ArgAt<InstallRequest>(0);
                return OperationResult.Ok("Installed");
            });

        (int code, string stdout, string _) = await InvokeAsync(
            [
                "install",
                "--preset", "barebones",
                "--product", "ProPlus2024Retail",
                "--channel", "Current",
                "--arch", "x64",
                "--lang", "en-us,MatchOS",
                "--optimize", "aggressive",
                "--proxy", "http://127.0.0.1:8080",
                "--json"
            ],
            services);

        code.Should().Be(0);
        Assert.NotNull(captured);
        captured.Configuration.Product.Should().Be("ProPlus2024Retail");
        captured.Configuration.Channel.Should().Be("Current");
        captured.Configuration.Arch.Should().Be("64");
        captured.Configuration.ExcludeApps.Should().Contain("Teams");
        captured.Optimize.Should().Be(OptimizationMode.Aggressive);
        captured.ProxyUrl.Should().Be("http://127.0.0.1:8080");
        captured.DownloadOnly.Should().BeFalse();
        stdout.Should().Contain("\"success\":true");
    }

    [Fact]
    public async Task DownloadCommandInvokesInstallServiceInDownloadOnlyMode()
    {
        OmiCliServices services = CreateMockServices();
        InstallRequest? captured = null;
        services.Install.ExecuteAsync(Arg.Any<InstallRequest>(), Arg.Any<IProgress<ProgressEvent>?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                captured = call.ArgAt<InstallRequest>(0);
                return OperationResult.Ok("Downloaded");
            });

        (int code, string _, string _) = await InvokeAsync(
            ["download", "--product", "O365ProPlusRetail", "--channel", "MonthlyEnterprise", "--cache", @"D:\Cache"],
            services);

        code.Should().Be(0);
        Assert.NotNull(captured);
        captured.DownloadOnly.Should().BeTrue();
        captured.CacheDirectory.Should().Be(@"D:\Cache");
        captured.Optimize.Should().Be(OptimizationMode.None);
    }

    [Fact]
    public async Task InstallCommandWithNoElevateWhenNotElevatedExitsWithCode4()
    {
        OmiCliServices services = CreateMockServices(elevated: false);

        (int code, string _, string stderr) = await InvokeAsync(
            ["install", "--preset", "barebones", "--no-elevate"],
            services);

        code.Should().Be((int)ExitCode.ElevationRequired);
        stderr.Should().Contain("ElevationRequired");
        await services.Install.DidNotReceive().ExecuteAsync(
            Arg.Any<InstallRequest>(),
            Arg.Any<IProgress<ProgressEvent>?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RunCommandWithJsonStreamsNdjsonProgressEventsMatchingPlan74Contract()
    {
        OmiCliServices services = CreateMockServices();
        services.Install.ExecuteAsync(Arg.Any<InstallRequest>(), Arg.Any<IProgress<ProgressEvent>?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                IProgress<ProgressEvent>? progress = call.ArgAt<IProgress<ProgressEvent>?>(1);
                progress?.Report(new ProgressEvent(
                    new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero),
                    "install",
                    "download",
                    "part-3",
                    42,
                    104_857_600,
                    250_000_000,
                    "Downloading part 3"));
                progress?.Report(new ProgressEvent(
                    new DateTimeOffset(2025, 1, 1, 0, 1, 0, TimeSpan.Zero),
                    "install",
                    "done",
                    "",
                    100,
                    250_000_000,
                    250_000_000,
                    "Completed"));
                return OperationResult.Ok("Done");
            });

        (int code, string stdout, string _) = await InvokeAsync(
            ["run", "install", "--preset", "barebones", "--json"],
            services);

        code.Should().Be(0);
        string[] lines = stdout.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        lines.Should().HaveCount(3);

        // Line 1: NDJSON ProgressEvent golden fields per plan.md §7.4
        using JsonDocument line1 = JsonDocument.Parse(lines[0]);
        line1.RootElement.GetProperty("ts").GetString().Should().Be("2025-01-01T00:00:00+00:00");
        line1.RootElement.GetProperty("op").GetString().Should().Be("install");
        line1.RootElement.GetProperty("step").GetString().Should().Be("download");
        line1.RootElement.GetProperty("subStep").GetString().Should().Be("part-3");
        line1.RootElement.GetProperty("percent").GetInt32().Should().Be(42);
        line1.RootElement.GetProperty("bytesDone").GetInt64().Should().Be(104_857_600);
        line1.RootElement.GetProperty("bytesTotal").GetInt64().Should().Be(250_000_000);
        line1.RootElement.GetProperty("message").GetString().Should().Be("Downloading part 3");

        // Line 3: Final OperationResult
        using JsonDocument line3 = JsonDocument.Parse(lines[2]);
        line3.RootElement.GetProperty("success").GetBoolean().Should().BeTrue();
        line3.RootElement.GetProperty("exitCode").GetInt32().Should().Be(0);
    }

    [Fact]
    public async Task ModifyChannelTelemetryAndUninstallCommandsWireToCoreServices()
    {
        OmiCliServices services = CreateMockServices();
        services.Modify.ModifyAsync(Arg.Any<ModifyRequest>(), Arg.Any<IProgress<ProgressEvent>?>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("Modified"));
        services.Channel.GetCurrentChannel().Returns(OperationResult.Ok("Current"));
        services.Channel.SetAsync(Arg.Any<ChannelRequest>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("Switched"));
        services.Telemetry.ApplyAsync(Arg.Any<TelemetryOptions>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("Applied"));
        services.Telemetry.RevertAsync(Arg.Any<TelemetryOptions>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("Reverted"));
        services.Modify.UninstallAsync(
                Arg.Any<bool>(), Arg.Any<bool>(), Arg.Any<bool>(),
                Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<bool>(),
                Arg.Any<IProgress<ProgressEvent>?>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("Uninstalled"));

        (int modCode, _, _) = await InvokeAsync(["modify", "--add", "Word", "--remove", "Access,Teams", "--channel", "Current"], services);
        (int chGetCode, _, _) = await InvokeAsync(["channel", "--get"], services);
        (int chSetCode, _, _) = await InvokeAsync(["channel", "--set", "MonthlyEnterprise"], services);
        (int telApplyCode, _, _) = await InvokeAsync(["telemetry", "apply", "--scope", "both", "--delete-tasks", "--hosts-block", "--reapply"], services);
        (int telRevCode, _, _) = await InvokeAsync(["telemetry", "revert", "--scope", "user"], services);
        (int uninstCode, _, _) = await InvokeAsync(["uninstall", "--all"], services);

        modCode.Should().Be(0);
        chGetCode.Should().Be(0);
        chSetCode.Should().Be(0);
        telApplyCode.Should().Be(0);
        telRevCode.Should().Be(0);
        uninstCode.Should().Be(0);

        await services.Telemetry.Received(1).ApplyAsync(
            Arg.Is<TelemetryOptions>(o => o.Scope == TelemetryScope.Both && o.DeleteTasks && o.HostsBlock && o.Reapply),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(ExitCode.PreflightFailed, 3)]
    [InlineData(ExitCode.NetworkFailure, 5)]
    [InlineData(ExitCode.OdtFailed, 6)]
    [InlineData(ExitCode.TelemetryPartial, 7)]
    [InlineData(ExitCode.VerificationMismatch, 8)]
    [InlineData(ExitCode.OfficeNotInstalled, 10)]
    public async Task ExitCodeContractPropagatesFromCoreServices(ExitCode serviceCode, int expectedProcessCode)
    {
        OmiCliServices services = CreateMockServices();
        services.Channel.SetAsync(Arg.Any<ChannelRequest>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Fail(serviceCode, "Simulated failure"));

        (int code, _, _) = await InvokeAsync(["channel", "--set", "Current"], services);
        code.Should().Be(expectedProcessCode);
    }

    [Fact]
    public async Task InvalidArgumentsReturnExitCode2()
    {
        OmiCliServices services = CreateMockServices();

        (int badList, _, _) = await InvokeAsync(["list", "unknown"], services);
        (int badChan, _, _) = await InvokeAsync(["channel"], services);
        (int unknownFlag, _, _) = await InvokeAsync(["detect", "--bogus-flag"], services);

        badList.Should().Be(2);
        badChan.Should().Be(2);
        unknownFlag.Should().Be(2);
    }

    [Fact]
    public async Task InstallBarebonesAggressiveThenTelemetryReapplyIsIdempotentEndToEnd()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"omi-e2e-m9-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            string setupExe = Path.Combine(tempRoot, "setup.exe");
            await File.WriteAllBytesAsync(setupExe, [0x4D, 0x5A]);
            string hostsPath = Path.Combine(tempRoot, "hosts");
            await File.WriteAllTextAsync(hostsPath, "127.0.0.1 localhost\r\n");

            bool officeInstalled = false;
            IRegistryReader regReader = Substitute.For<IRegistryReader>();
            regReader.KeyExists(PreflightService.ClickToRunConfigKey).Returns(_ => officeInstalled);
            regReader.GetString(PreflightService.ClickToRunConfigKey, "ProductReleaseIds")
                .Returns(_ => officeInstalled ? "O365ProPlusRetail" : null);
            regReader.GetString(PreflightService.ClickToRunConfigKey, "VersionToReport")
                .Returns(_ => officeInstalled ? "16.0.18025.20160" : null);

            List<(string Key, string Name, int Value)> writes = [];
            IRegistryWriter regWriter = Substitute.For<IRegistryWriter>();
            regWriter.When(w => w.SetDword(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>()))
                .Do(c => writes.Add((c.ArgAt<string>(0), c.ArgAt<string>(1), c.ArgAt<int>(2))));

            IProcessRunner runner = Substitute.For<IProcessRunner>();
            runner.RunAsync(setupExe, Arg.Any<IReadOnlyList<string>>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    if (call.ArgAt<IReadOnlyList<string>>(1)[0] == "/configure")
                    {
                        officeInstalled = true;
                    }

                    return new ProcessRunResult(0, "", "");
                });

            ISchtasksRunner schtasks = Substitute.For<ISchtasksRunner>();
            schtasks.TaskExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
            schtasks.ChangeTaskStateAsync(Arg.Any<string>(), false, Arg.Any<CancellationToken>())
                .Returns(new ProcessRunResult(0, "", ""));

            IEnvironmentProbe env = Substitute.For<IEnvironmentProbe>();
            env.IsElevated().Returns(true);
            env.GetRunningProcessNames().Returns([]);

            IElevationHelper elevation = Substitute.For<IElevationHelper>();
            elevation.IsElevated().Returns(true);
            elevation.EnsureElevatedOrRelaunch(Arg.Any<IReadOnlyList<string>>(), Arg.Any<bool>()).Returns((int?)null);

            using LogService log = new("e2e", tempRoot);
            IOmiHttpClientFactory http = Substitute.For<IOmiHttpClientFactory>();
            DetectService detect = new(regReader);
            PreflightService preflight = new(regReader, env, http, log);
            using DownloadService download = new(http, log);
            OdtService odt = new(runner, http, log, tempRoot, tempRoot);
            TelemetryService telemetry = new(regWriter, schtasks, new WindowsHostsFileStore(hostsPath), log);
            CheckpointStore checkpoints = new(Path.Combine(tempRoot, "state"));
            InstallService install = new(preflight, download, odt, checkpoints, log, telemetry);
            ChannelService channel = new(regReader, regWriter, env, runner, detect, log);
            ModifyService modify = new(detect, preflight, odt, channel, checkpoints, log, telemetry);

            OmiCliServices realServices = new(
                detect, preflight, download, odt, install, telemetry, channel, modify, elevation, log,
                new OfficeAuditService(detect, regReader, schtasks, new WindowsHostsFileStore(hostsPath), env, log));

            (int installCode, _, _) = await InvokeAsync(
                ["install", "--preset", "barebones", "--optimize", "aggressive", "--odt", setupExe, "--from-cache", tempRoot],
                realServices);

            installCode.Should().Be(0);
            List<(string Key, string Name, int Value)> firstWrites = [.. writes];
            string hostsAfterInstall = await File.ReadAllTextAsync(hostsPath);
            firstWrites.Should().HaveCount(14);
            hostsAfterInstall.Should().Contain(TelemetryService.HostsBeginMarker);

            writes.Clear();
            (int reapplyCode, _, _) = await InvokeAsync(
                ["telemetry", "apply", "--reapply", "--scope", "both", "--hosts-block"],
                realServices);

            reapplyCode.Should().Be(0);
            writes.Should().Equal(firstWrites);
            (await File.ReadAllTextAsync(hostsPath)).Should().Be(hostsAfterInstall);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public async Task AboutAndAuditCommandsReturnAttributionAndAuditDetails()
    {
        OmiCliServices services = CreateMockServices();
        services.Audit.RunAuditAsync(Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("Audit ok", new Dictionary<string, string> { ["PrivacyScore"] = "90" }));

        (int aboutCode, string aboutJson, string _) = await InvokeAsync(["about", "--json"], services);
        aboutCode.Should().Be(0);
        aboutJson.Should().Contain("Dr. Sohil Momin");
        aboutJson.Should().Contain("https://drsamonline.github.io");

        (int auditCode, string auditJson, string _) = await InvokeAsync(["audit", "--json"], services);
        auditCode.Should().Be(0);
        auditJson.Should().Contain("\"PrivacyScore\":\"90\"");
    }

    [Fact]
    public async Task UpdateCommandTranslatesFlagsToChannelUpdateRequest()
    {
        OmiCliServices services = CreateMockServices();
        UpdateRequest? captured = null;
        services.Channel.UpdateAsync(Arg.Any<UpdateRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                captured = call.ArgAt<UpdateRequest>(0);
                return OperationResult.Ok("Update triggered", new Dictionary<string, string>
                {
                    ["CurrentVersion"] = "16.0.18526.20168"
                });
            });

        (int code, string stdout, string _) = await InvokeAsync(
            ["update", "--target-version", "16.0.18526.20168", "--silent", "--force-shutdown", "--dry-run", "--json"],
            services);

        code.Should().Be(0);
        captured.Should().NotBeNull();
        captured!.TargetVersion.Should().Be("16.0.18526.20168");
        captured.Silent.Should().BeTrue();
        captured.ForceShutdown.Should().BeTrue();
        captured.DryRun.Should().BeTrue();
        stdout.Should().Contain("16.0.18526.20168");
    }

    [Fact]
    public async Task ChannelDryRunAndRunInstallOptionsTranslateCorrectly()
    {
        OmiCliServices services = CreateMockServices(elevated: false);
        ChannelRequest? capturedChannel = null;
        services.Channel.SetAsync(Arg.Any<ChannelRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                capturedChannel = call.ArgAt<ChannelRequest>(0);
                return OperationResult.Ok("Dry-run channel ok");
            });

        (int chCode, _, _) = await InvokeAsync(["channel", "--set", "MonthlyEnterprise", "--dry-run"], services);
        chCode.Should().Be(0);
        capturedChannel.Should().NotBeNull();
        capturedChannel!.DryRun.Should().BeTrue();
        capturedChannel.TriggerUpdate.Should().BeFalse();

        InstallRequest? capturedRun = null;
        services.Install.ExecuteAsync(Arg.Any<InstallRequest>(), Arg.Any<IProgress<ProgressEvent>?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                capturedRun = call.ArgAt<InstallRequest>(0);
                return OperationResult.Ok("Dry-run run ok");
            });

        (int runCode, _, _) = await InvokeAsync(
            ["run", "install", "--preset", "barebones", "--remove-msi", "--target-version", "16.0.17928.20156", "--dry-run", "--json"],
            services);
        runCode.Should().Be(0);
        capturedRun.Should().NotBeNull();
        capturedRun!.Configuration.RemoveMsi.Should().BeTrue();
        capturedRun.Configuration.TargetVersion.Should().Be("16.0.17928.20156");
    }

    private static async Task<(int Code, string Stdout, string Stderr)> InvokeAsync(
        string[] args,
        OmiCliServices services)
    {
        using StringWriter stdout = new();
        using StringWriter stderr = new();
        int code = await OmiCliApplication.RunAsync(args, services, stdout, stderr);
        return (code, stdout.ToString(), stderr.ToString());
    }

    private static OmiCliServices CreateMockServices(bool elevated = true)
    {
        IElevationHelper elevation = Substitute.For<IElevationHelper>();
        elevation.IsElevated().Returns(elevated);
        elevation.EnsureElevatedOrRelaunch(Arg.Any<IReadOnlyList<string>>(), Arg.Any<bool>())
            .Returns(call =>
            {
                if (elevated)
                {
                    return null;
                }

                return (int)ExitCode.ElevationRequired;
            });

        return new OmiCliServices(
            Detect: Substitute.For<IDetectService>(),
            Preflight: Substitute.For<IPreflightService>(),
            Download: Substitute.For<IDownloadService>(),
            Odt: Substitute.For<IOdtService>(),
            Install: Substitute.For<IInstallService>(),
            Telemetry: Substitute.For<ITelemetryService>(),
            Channel: Substitute.For<IChannelService>(),
            Modify: Substitute.For<IModifyService>(),
            Elevation: elevation,
            Log: Substitute.For<ILogService>(),
            AuditService: Substitute.For<IOfficeAuditService>());
    }
}
