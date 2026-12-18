namespace Omi.Core.Models;

/// <summary>
/// Snapshot of an existing Click-to-Run Office installation discovered in the Windows Registry.
/// </summary>
/// <param name="IsInstalled">Whether a Click-to-Run installation was found.</param>
/// <param name="ProductReleaseIds">Comma-separated <c>ProductReleaseIds</c> registered under Click-to-Run.</param>
/// <param name="Channel">Resolved ODT channel name (or raw <c>UpdateChannel</c> string).</param>
/// <param name="UpdateChannelId">Raw <c>UpdateChannelId</c> GUID string, if present.</param>
/// <param name="Arch">Normalized architecture (<c>"64"</c> or <c>"32"</c>), if detected.</param>
/// <param name="Version">Installed Click-to-Run version (<c>VersionToReport</c>).</param>
/// <param name="ClientFolder">Click-to-Run client folder path.</param>
public sealed record ExistingOfficeInstall(
    bool IsInstalled,
    string? ProductReleaseIds,
    string? Channel,
    string? UpdateChannelId,
    string? Arch,
    string? Version,
    string? ClientFolder);
