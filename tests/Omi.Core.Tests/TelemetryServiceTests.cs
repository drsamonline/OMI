using FluentAssertions;
using NSubstitute;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.Native;
using Omi.Core.Services;

namespace Omi.Core.Tests;

public sealed class TelemetryServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"omi-tel-tests-{Guid.NewGuid():N}");

    [Fact]
    public async Task ApplyAsyncBothScopeWithHostsWritesAllPlan55EntriesAndIsIdempotent()
    {
        RecordingRegistryWriter registry = new();
        ISchtasksRunner schtasks = Substitute.For<ISchtasksRunner>();
        schtasks.TaskExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        schtasks.ChangeTaskStateAsync(Arg.Any<string>(), false, Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(0, "", ""));

        Directory.CreateDirectory(_tempDir);
        string hostsPath = Path.Combine(_tempDir, "hosts");
        await File.WriteAllTextAsync(hostsPath, "127.0.0.1 localhost\r\n");
        WindowsHostsFileStore hosts = new(hostsPath);

        TelemetryService sut = new(registry, schtasks, hosts, Substitute.For<ILogService>());
        TelemetryOptions options = new(TelemetryScope.Both, DeleteTasks: false, HostsBlock: true, Reapply: false);

        OperationResult first = await sut.ApplyAsync(options);
        List<(string Key, string Name, int Value)> firstWrites = [.. registry.Writes];
        string firstHostsContent = await File.ReadAllTextAsync(hostsPath);

        registry.Writes.Clear();
        OperationResult second = await sut.ApplyAsync(options with { Reapply = true });
        List<(string Key, string Name, int Value)> secondWrites = [.. registry.Writes];
        string secondHostsContent = await File.ReadAllTextAsync(hostsPath);

        first.Success.Should().BeTrue();
        second.Success.Should().BeTrue();

        // Exact 9 HKCU + 5 HKLM DWORD entries from plan.md §5.5
        firstWrites.Should().HaveCount(14);
        firstWrites.Should().Contain((TelemetryService.HkcuTelemetryKey, "EnableTelemetry", 0));
        firstWrites.Should().Contain((TelemetryService.HkcuTelemetryKey, "DisableTelemetry", 1));
        firstWrites.Should().Contain((TelemetryService.HkcuFeedbackKey, "Enabled", 0));
        firstWrites.Should().Contain((TelemetryService.HkcuFeedbackKey, "IncludeEmail", 0));
        firstWrites.Should().Contain((TelemetryService.HkcuGeneralKey, "ShownFirstRunOptin", 1));
        firstWrites.Should().Contain((TelemetryService.HkcuPrivacyKey, "DisconnectedState", 2));
        firstWrites.Should().Contain((TelemetryService.HkcuPrivacyKey, "UserContentDisabled", 1));
        firstWrites.Should().Contain((TelemetryService.HkcuPrivacyKey, "DownloadContentDisabled", 1));
        firstWrites.Should().Contain((TelemetryService.HkcuPrivacyKey, "ConnectedExperiencesDisabled", 1));
        firstWrites.Should().Contain((TelemetryService.HklmPolicyPrivacyKey, "DisableTelemetry", 1));
        firstWrites.Should().Contain((TelemetryService.HklmPolicyPrivacyKey, "DisableAriaTelemetry", 1));
        firstWrites.Should().Contain((TelemetryService.HklmPolicyPrivacyKey, "DisableCustomerExperienceImprovementProgram", 1));
        firstWrites.Should().Contain((TelemetryService.HklmPolicyPrivacyKey, "DisableConnectedExperience", 1));
        firstWrites.Should().Contain((TelemetryService.HklmPolicyInternetKey, "UseOnlineContent", 0));

        // Never touch ExperimentConfigs\Ecs
        firstWrites.Should().NotContain(w => w.Key.Contains("ExperimentConfigs", StringComparison.OrdinalIgnoreCase));

        // Idempotency: second call writes the exact same set and produces byte-identical hosts file
        secondWrites.Should().Equal(firstWrites);
        secondHostsContent.Should().Be(firstHostsContent);
        firstHostsContent.Should().Contain("127.0.0.1 localhost");
        firstHostsContent.Should().Contain(TelemetryService.HostsBeginMarker);
        firstHostsContent.Should().Contain("0.0.0.0 telemetry.urs.microsoft.com");
        firstHostsContent.Should().Contain(TelemetryService.HostsEndMarker);

        foreach (string task in TelemetryService.ScheduledTaskNames)
        {
            await schtasks.Received(2).ChangeTaskStateAsync(task, false, Arg.Any<CancellationToken>());
        }
    }

    [Fact]
    public async Task RevertAsyncDeletesHkcuSetsHklmToZeroReEnablesTasksAndRemovesHostsBlock()
    {
        RecordingRegistryWriter registry = new();
        ISchtasksRunner schtasks = Substitute.For<ISchtasksRunner>();
        schtasks.TaskExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        schtasks.ChangeTaskStateAsync(Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(0, "", ""));

        Directory.CreateDirectory(_tempDir);
        string hostsPath = Path.Combine(_tempDir, "hosts");
        await File.WriteAllTextAsync(hostsPath, "127.0.0.1 localhost\r\n");
        WindowsHostsFileStore hosts = new(hostsPath);

        TelemetryService sut = new(registry, schtasks, hosts, Substitute.For<ILogService>());
        TelemetryOptions options = new(TelemetryScope.Both, DeleteTasks: false, HostsBlock: true);

        await sut.ApplyAsync(options);
        registry.Writes.Clear();
        registry.Deletions.Clear();

        OperationResult revert = await sut.RevertAsync(options);

        revert.Success.Should().BeTrue();
        revert.ExitCode.Should().Be(ExitCode.Success);

        // HKCU keys deleted (9 values)
        registry.Deletions.Should().HaveCount(9);
        registry.Deletions.Should().Contain((TelemetryService.HkcuTelemetryKey, "EnableTelemetry"));
        registry.Deletions.Should().Contain((TelemetryService.HkcuPrivacyKey, "ConnectedExperiencesDisabled"));

        // HKLM policies set to 0, NOT deleted (5 values)
        registry.Writes.Should().HaveCount(5);
        registry.Writes.Should().OnlyContain(w => w.Key.StartsWith("HKLM\\", StringComparison.Ordinal) && w.Value == 0);
        registry.Deletions.Should().NotContain(d => d.Key.StartsWith("HKLM\\", StringComparison.Ordinal));

        // Tasks re-enabled
        foreach (string task in TelemetryService.ScheduledTaskNames)
        {
            await schtasks.Received(1).ChangeTaskStateAsync(task, true, Arg.Any<CancellationToken>());
        }

        // Hosts section cleanly removed while keeping original entries
        string hostsAfterRevert = await File.ReadAllTextAsync(hostsPath);
        hostsAfterRevert.Trim().Should().Be("127.0.0.1 localhost");
        hostsAfterRevert.Should().NotContain(TelemetryService.HostsBeginMarker);
    }

    [Fact]
    public async Task ApplyAsyncModesNoneStandardAndAggressiveFollowPlan9Contract()
    {
        RecordingRegistryWriter registry = new();
        ISchtasksRunner schtasks = Substitute.For<ISchtasksRunner>();
        schtasks.TaskExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        schtasks.ChangeTaskStateAsync(Arg.Any<string>(), false, Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(0, "", ""));

        Directory.CreateDirectory(_tempDir);
        string hostsPath = Path.Combine(_tempDir, "hosts");
        WindowsHostsFileStore hosts = new(hostsPath);
        TelemetryService sut = new(registry, schtasks, hosts, Substitute.For<ILogService>());

        OperationResult none = await sut.ApplyAsync(OptimizationMode.None);
        none.Success.Should().BeTrue();
        registry.Writes.Should().BeEmpty();

        OperationResult standard = await sut.ApplyAsync(OptimizationMode.Standard);
        standard.Success.Should().BeTrue();
        registry.Writes.Should().HaveCount(9);
        registry.Writes.Should().OnlyContain(w => w.Key.StartsWith("HKCU\\", StringComparison.Ordinal));
        File.Exists(hostsPath).Should().BeFalse();

        registry.Writes.Clear();
        OperationResult aggressive = await sut.ApplyAsync(OptimizationMode.Aggressive);
        aggressive.Success.Should().BeTrue();
        registry.Writes.Should().HaveCount(14);
        File.Exists(hostsPath).Should().BeTrue();
    }

    [Fact]
    public async Task ApplyAsyncDeleteTasksAndPartialFailureReturnTelemetryPartial()
    {
        IRegistryWriter registry = Substitute.For<IRegistryWriter>();
        registry.When(r => r.SetDword(TelemetryService.HklmPolicyPrivacyKey, "DisableTelemetry", 1))
            .Do(_ => throw new UnauthorizedAccessException("Access denied"));

        ISchtasksRunner schtasks = Substitute.For<ISchtasksRunner>();
        schtasks.TaskExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        schtasks.DeleteTaskAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(0, "", ""));

        IHostsFileStore hosts = Substitute.For<IHostsFileStore>();
        TelemetryService sut = new(registry, schtasks, hosts, Substitute.For<ILogService>());

        OperationResult result = await sut.ApplyAsync(new TelemetryOptions(TelemetryScope.Machine, DeleteTasks: true));

        result.Success.Should().BeFalse();
        result.ExitCode.Should().Be(ExitCode.TelemetryPartial);
        await schtasks.Received(TelemetryService.ScheduledTaskNames.Count)
            .DeleteTaskAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConfigureReapplyTaskAsyncRegistersAndRemovesMonthlyTask()
    {
        ISchtasksRunner schtasks = Substitute.For<ISchtasksRunner>();
        schtasks.CreateMonthlyTaskAsync(TelemetryService.ReapplyTaskName, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(0, "SUCCESS", ""));
        schtasks.TaskExistsAsync(TelemetryService.ReapplyTaskName, Arg.Any<CancellationToken>())
            .Returns(true);
        schtasks.DeleteTaskAsync(TelemetryService.ReapplyTaskName, Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(0, "SUCCESS", ""));

        TelemetryService sut = new(
            Substitute.For<IRegistryWriter>(),
            schtasks,
            Substitute.For<IHostsFileStore>(),
            Substitute.For<ILogService>());

        OperationResult enableRes = await sut.ConfigureReapplyTaskAsync(true, @"C:\OMI\omi-cli.exe");
        enableRes.Success.Should().BeTrue();
        await schtasks.Received(1).CreateMonthlyTaskAsync(
            TelemetryService.ReapplyTaskName,
            Arg.Is<string>(cmd => cmd.Contains("telemetry apply --reapply", StringComparison.Ordinal)),
            Arg.Any<CancellationToken>());

        bool scheduled = await sut.IsReapplyTaskScheduledAsync();
        scheduled.Should().BeTrue();

        OperationResult disableRes = await sut.ConfigureReapplyTaskAsync(false);
        disableRes.Success.Should().BeTrue();
        await schtasks.Received(1).DeleteTaskAsync(TelemetryService.ReapplyTaskName, Arg.Any<CancellationToken>());
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class RecordingRegistryWriter : IRegistryWriter
    {
        public List<(string Key, string Name, int Value)> Writes { get; } = [];
        public List<(string Key, string Name)> Deletions { get; } = [];

        public void SetDword(string keyPath, string valueName, int value)
        {
            Writes.Add((keyPath, valueName, value));
        }

        public void SetString(string keyPath, string valueName, string value)
        {
        }

        public void DeleteValue(string keyPath, string valueName)
        {
            Deletions.Add((keyPath, valueName));
        }
    }
}
