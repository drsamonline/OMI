namespace Omi.Core.Models;

/// <summary>
/// Comprehensive diagnostic report covering Office Click-to-Run state, legacy MSI remnants,
/// telemetry drift, scheduled tasks, hosts blocking, and cleanable ODT/OMI temp clutter.
/// </summary>
public sealed record OfficeAuditReport(
    ExistingOfficeInstall ExistingInstall,
    IReadOnlyList<string> InstalledApps,
    IReadOnlyList<string> ExcludedApps,
    IReadOnlyList<string> LegacyMsiEntries,
    IReadOnlyList<string> RunningOfficeProcesses,
    int TelemetryHardenedCount,
    int TelemetryTotalCount,
    IReadOnlyList<string> DriftedTelemetryEntries,
    int ActiveScheduledTasksCount,
    bool HostsBlockActive,
    bool ReapplyTaskScheduled,
    long CleanableBytes,
    IReadOnlyList<string> CleanablePaths,
    int PrivacyScore,
    IReadOnlyList<string> Recommendations);
