using FluentAssertions;
using NSubstitute;
using Omi.Core.Configuration;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.Services;
using Omi.Core.StateMachine;

namespace Omi.Core.Tests;

public sealed class ModifyServiceTests : IDisposable
{
    private readonly string _tempStateDir = Path.Combine(Path.GetTempPath(), $"omi-mod-tests-{Guid.NewGuid():N}");

    [Fact]
    public async Task ModifyAsyncAddsAndRemovesAppsWithoutFullReinstall()
    {
        IDetectService detect = Substitute.For<IDetectService>();
        detect.Detect().Returns(new ExistingOfficeInstall(
            true, "O365ProPlusRetail", "MonthlyEnterprise", "55336b82-a18d-4dd6-b5f6-9e5095c314a6", "64", "16.0.1", null));
        detect.GetExcludedApps("O365ProPlusRetail").Returns(["Access", "Bing", "Publisher", "Teams"]);

        IPreflightService preflight = Substitute.For<IPreflightService>();
        preflight.RunAsync(Arg.Any<PreflightRequest>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("ok"));

        ConfigurationModel? configuredModel = null;
        IOdtService odt = Substitute.For<IOdtService>();
        odt.RunConfigureAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                configuredModel = call.ArgAt<ConfigurationModel>(0);
                return OperationResult.Ok("modified");
            });

        IChannelService channels = Substitute.For<IChannelService>();
        IInstallOptimizer optimizer = Substitute.For<IInstallOptimizer>();
        optimizer.ApplyAsync(OptimizationMode.Standard, Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("optimized"));

        CheckpointStore checkpoints = new(_tempStateDir);
        ModifyService sut = new(detect, preflight, odt, channels, checkpoints, Substitute.For<ILogService>(), optimizer);

        OperationResult result = await sut.ModifyAsync(new ModifyRequest(
            AddApps: ["Publisher"],
            RemoveApps: ["OneDrive"],
            Optimize: OptimizationMode.Standard,
            OperationId: "mod-delta-01"));

        result.Success.Should().BeTrue();
        Assert.NotNull(configuredModel);
        configuredModel.ExcludeApps.Should().Equal("Access", "Bing", "OneDrive", "Teams");
        await optimizer.Received(1).ApplyAsync(OptimizationMode.Standard, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ModifyAsyncWhenOdtFailsRollsBackToPreviousConfigurationXml()
    {
        IDetectService detect = Substitute.For<IDetectService>();
        detect.Detect().Returns(new ExistingOfficeInstall(
            true, "O365ProPlusRetail", "MonthlyEnterprise", "55336b82-a18d-4dd6-b5f6-9e5095c314a6", "64", "16.0.1", null));
        detect.GetExcludedApps("O365ProPlusRetail").Returns(["Bing", "Teams"]);

        IPreflightService preflight = Substitute.For<IPreflightService>();
        preflight.RunAsync(Arg.Any<PreflightRequest>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("ok"));

        List<ConfigurationModel> invokedModels = [];
        IOdtService odt = Substitute.For<IOdtService>();
        odt.RunConfigureAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                invokedModels.Add(call.ArgAt<ConfigurationModel>(0));
                return invokedModels.Count == 1
                    ? OperationResult.Fail(ExitCode.OdtFailed, "Simulated ODT failure")
                    : OperationResult.Ok("Rollback succeeded");
            });

        CheckpointStore checkpoints = new(_tempStateDir);
        ModifyService sut = new(
            detect,
            preflight,
            odt,
            Substitute.For<IChannelService>(),
            checkpoints,
            Substitute.For<ILogService>());

        OperationResult result = await sut.ModifyAsync(new ModifyRequest(
            RemoveApps: ["Access"],
            OperationId: "mod-rollback-01"));

        result.Success.Should().BeFalse();
        result.ExitCode.Should().Be(ExitCode.OdtFailed);
        Assert.NotNull(result.Details);
        result.Details["RollbackSucceeded"].Should().Be("True");

        invokedModels.Should().HaveCount(2);
        invokedModels[0].ExcludeApps.Should().Equal("Access", "Bing", "Teams");
        invokedModels[1].ExcludeApps.Should().Equal("Bing", "Teams");
    }

    [Fact]
    public async Task UninstallAsyncUsesOdtRemoveAll()
    {
        IDetectService detect = Substitute.For<IDetectService>();
        detect.Detect().Returns(new ExistingOfficeInstall(true, "O365ProPlusRetail", "Current", null, "64", "16.0.1", null));

        IPreflightService preflight = Substitute.For<IPreflightService>();
        preflight.RunAsync(Arg.Any<PreflightRequest>(), Arg.Any<CancellationToken>())
            .Returns(OperationResult.Ok("ok"));

        ConfigurationModel? sentModel = null;
        IOdtService odt = Substitute.For<IOdtService>();
        odt.RunConfigureAsync(Arg.Any<ConfigurationModel>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                sentModel = call.ArgAt<ConfigurationModel>(0);
                return OperationResult.Ok("removed");
            });

        ModifyService sut = new(
            detect,
            preflight,
            odt,
            Substitute.For<IChannelService>(),
            new CheckpointStore(_tempStateDir),
            Substitute.For<ILogService>());

        OperationResult res = await sut.UninstallAsync(all: true, forceAppShutdown: true);

        res.Success.Should().BeTrue();
        Assert.NotNull(sentModel);
        sentModel.RemoveAll.Should().BeTrue();
        sentModel.ForceAppShutdown.Should().BeTrue();
    }

    [Fact]
    public async Task ModifyAsyncValidatesOverlapUnknownAppAndMissingOffice()
    {
        IDetectService detect = Substitute.For<IDetectService>();
        detect.Detect().Returns(new ExistingOfficeInstall(false, null, null, null, null, null, null));

        ModifyService missingSut = new(
            detect,
            Substitute.For<IPreflightService>(),
            Substitute.For<IOdtService>(),
            Substitute.For<IChannelService>(),
            new CheckpointStore(_tempStateDir),
            Substitute.For<ILogService>());

        (await missingSut.ModifyAsync(new ModifyRequest())).ExitCode.Should().Be(ExitCode.OfficeNotInstalled);

        detect.Detect().Returns(new ExistingOfficeInstall(true, "O365ProPlusRetail", "Current", null, "64", "16.0.1", null));
        (await missingSut.ModifyAsync(new ModifyRequest(AddApps: ["Word"], RemoveApps: ["Word"]))).ExitCode.Should().Be(ExitCode.BadArgs);
        (await missingSut.ModifyAsync(new ModifyRequest(AddApps: ["NotAnApp"]))).ExitCode.Should().Be(ExitCode.BadArgs);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempStateDir))
        {
            Directory.Delete(_tempStateDir, recursive: true);
        }
    }
}
