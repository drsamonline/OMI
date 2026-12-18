using FluentAssertions;
using NSubstitute;
using Omi.Core.Models;
using Omi.Core.Native;
using Omi.Core.Services;

namespace Omi.Core.Tests;

public sealed class DetectServiceTests
{
    [Fact]
    public void GetStatusWhenNotInstalledReturnsOfficeNotInstalled()
    {
        IRegistryReader registry = Substitute.For<IRegistryReader>();
        registry.KeyExists(PreflightService.ClickToRunConfigKey).Returns(false);

        DetectService sut = new(registry);
        OperationResult result = sut.GetStatus();

        result.Success.Should().BeFalse();
        result.ExitCode.Should().Be(ExitCode.OfficeNotInstalled);
    }

    [Fact]
    public void GetStatusWhenInstalledResolvesInstalledAndExcludedApps()
    {
        IRegistryReader registry = Substitute.For<IRegistryReader>();
        registry.KeyExists(PreflightService.ClickToRunConfigKey).Returns(true);
        registry.GetString(PreflightService.ClickToRunConfigKey, "ProductReleaseIds").Returns("O365ProPlusRetail");
        registry.GetString(PreflightService.ClickToRunConfigKey, "VersionToReport").Returns("16.0.18025.20160");
        registry.GetString(PreflightService.ClickToRunConfigKey, "UpdateChannelId").Returns("492350f6-3a01-4f97-b9c0-c7c6ddf67d60");
        registry.GetString(PreflightService.ClickToRunConfigKey, "Platform").Returns("x64");
        registry.GetString(PreflightService.ClickToRunConfigKey, "O365ProPlusRetail.ExcludedApps")
            .Returns("access,bing,groove,lync,onedrive,publisher,teams");

        DetectService sut = new(registry);
        OperationResult status = sut.GetStatus();

        status.Success.Should().BeTrue();
        Assert.NotNull(status.Details);
        status.Details["Channel"].Should().Be("Current");
        status.Details["Arch"].Should().Be("64");
        status.Details["ExcludedApps"].Should().Be("Access,Bing,Groove,Lync,OneDrive,Publisher,Teams");
        status.Details["InstalledApps"].Should().Be("Excel,OneNote,Outlook,PowerPoint,Word");
    }
}
