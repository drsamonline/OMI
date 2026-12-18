namespace Omi.Core.Models;

/// <summary>
/// Detailed findings produced by <see cref="Services.IPreflightService"/>.
/// </summary>
/// <param name="ExistingInstall">Detected Click-to-Run Office installation state.</param>
/// <param name="ArchMismatch">Whether <see cref="PreflightRequest.TargetArch"/> conflicts with an existing install.</param>
/// <param name="RunningOfficeProcesses">Running Office executable names that could block ODT configuration.</param>
/// <param name="AvailableDiskBytes">Detected free bytes on the target drive, if checked.</param>
/// <param name="HasSufficientDiskSpace">Whether available space satisfies <see cref="PreflightRequest.RequiredFreeBytes"/>.</param>
/// <param name="IsElevated">Whether the current process runs with Administrator privileges.</param>
/// <param name="NetworkReachable">Result of the CDN reachability probe, or <see langword="null"/> if skipped.</param>
/// <param name="EffectiveProxyUrl">Resolved proxy URL from flag or <c>HTTPS_PROXY</c>, if any.</param>
/// <param name="Warnings">Non-fatal diagnostic warnings.</param>
/// <param name="Errors">Blocking pre-flight errors.</param>
public sealed record PreflightReport(
    ExistingOfficeInstall ExistingInstall,
    bool ArchMismatch,
    IReadOnlyList<string> RunningOfficeProcesses,
    long? AvailableDiskBytes,
    bool HasSufficientDiskSpace,
    bool IsElevated,
    bool? NetworkReachable,
    string? EffectiveProxyUrl,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Errors);
