namespace Omi.Core.Models;

/// <summary>
/// Inputs controlling <see cref="Services.IPreflightService"/> validation checks per <c>plan.md §5.9</c>.
/// </summary>
/// <param name="TargetArch">Requested target architecture (<c>"64"</c>/<c>"x64"</c> or <c>"32"</c>/<c>"x86"</c>).</param>
/// <param name="TargetDriveRoot">Drive or directory path used to check available free disk space.</param>
/// <param name="RequiredFreeBytes">Minimum required free disk space in bytes (<c>0</c> skips disk check).</param>
/// <param name="RequireElevation">Whether administrator privileges are required for the operation.</param>
/// <param name="CheckNetwork">Whether to probe <c>officecdn.microsoft.com</c> reachability via HTTP HEAD.</param>
/// <param name="BlockIfOfficeRunning">Whether running Office processes should fail pre-flight.</param>
/// <param name="ProxyUrl">Optional explicit proxy URL; falls back to <c>HTTPS_PROXY</c>.</param>
public sealed record PreflightRequest(
    string? TargetArch = null,
    string? TargetDriveRoot = null,
    long RequiredFreeBytes = 0,
    bool RequireElevation = false,
    bool CheckNetwork = false,
    bool BlockIfOfficeRunning = true,
    string? ProxyUrl = null);
