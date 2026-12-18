using FluentAssertions;
using NSubstitute;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.Native;
using Omi.Core.Services;

namespace Omi.Core.Tests;

public sealed class OfficeAuditServiceTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"omi-audit-tests-{Guid.NewGuid():N}");

    [Fact]
    public async Task AuditAsyncDetectsLegacyMsiTelemetryDriftAndCleanableFootprint()
    {
        Directory.CreateDirectory(_tempRoot);
        string odtDir = Path.Combine(_tempRoot, "omi-odt");
        string opDir = Path.Combine(_tempRoot, "omi-op-123");
        Directory.CreateDirectory(odtDir);
        Directory.CreateDirectory(opDir);
        await File.WriteAllBytesAsync(Path.Combine(odtDir, "odt.log"), new byte[1024]);
        await File.WriteAllBytesAsync(Path.Combine(opDir, "configuration.xml"), new byte[512]);

        IDetectService detect = Substitute.For<IDetectService>();
        detect.Detect().Returns(new ExistingOfficeInstall(
            true, "O365ProPlusRetail", "MonthlyEnterprise", null, "64", "16.0.18025", null));
        detect.GetExcludedApps().Returns(["Bing", "Teams"]);

        IRegistryReader reg = Substitute.For<IRegistryReader>();
        reg.GetSubKeyNames(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
            .Returns(["Office15.PROPLUS", "OtherApp"]);
        reg.GetString(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Office15.PROPLUS", "DisplayName")
            .Returns("Microsoft Office Professional Plus 2013");
        reg.GetDword(TelemetryService.HkcuTelemetryKey, "DisableTelemetry").Returns(1);

        ISchtasksRunner schtasks = Substitute.For<ISchtasksRunner>();
        schtasks.TaskExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        IHostsFileStore hosts = Substitute.For<IHostsFileStore>();
        hosts.ReadAsync(Arg.Any<CancellationToken>()).Returns("127.0.0.1 localhost");

        IEnvironmentProbe env = Substitute.For<IEnvironmentProbe>();
        env.GetRunningProcessNames().Returns(["WINWORD", "explorer"]);

        OfficeAuditService sut = new(detect, reg, schtasks, hosts, env, Substitute.For<ILogService>(), _tempRoot, _tempRoot);
        OfficeAuditReport report = await sut.AuditAsync();

        report.LegacyMsiEntries.Should().ContainSingle(x => x.Contains("Office15.PROPLUS", StringComparison.Ordinal));
        report.RunningOfficeProcesses.Should().Equal("WINWORD");
        report.TelemetryHardenedCount.Should().Be(1);
        report.TelemetryTotalCount.Should().Be(14);
        report.CleanableBytes.Should().Be(1536);
        report.Recommendations.Should().HaveCountGreaterThanOrEqualTo(3);

        OperationResult clean = await sut.CleanLeftoversAsync();
        clean.Success.Should().BeTrue();
        Directory.Exists(odtDir).Should().BeFalse();
        Directory.Exists(opDir).Should().BeFalse();
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
