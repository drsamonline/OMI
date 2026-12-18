namespace Omi.Core.Models;

/// <summary>
/// Parameters for updating an already-installed Click-to-Run Office build via <c>OfficeC2RClient.exe</c>.
/// </summary>
/// <param name="TargetVersion">Optional target build number (for example <c>16.0.17928.20156</c>) passed via <c>updatetoversion=</c>.</param>
/// <param name="Silent">When <see langword="true"/>, suppresses the Office update UI via <c>displaylevel=false</c>.</param>
/// <param name="ForceShutdown">When <see langword="true"/>, passes <c>forceappshutdown=true</c> to close running Office apps.</param>
/// <param name="DryRun">When <see langword="true"/>, returns the planned command line without invoking <c>OfficeC2RClient.exe</c>.</param>
/// <param name="RequireElevation">Whether administrator privileges are required.</param>
/// <param name="ClientFolderOverride">Optional directory override containing <c>OfficeC2RClient.exe</c>.</param>
public sealed record UpdateRequest(
    string? TargetVersion = null,
    bool Silent = false,
    bool ForceShutdown = false,
    bool DryRun = false,
    bool RequireElevation = true,
    string? ClientFolderOverride = null);
