namespace Omi.Core.Models;

/// <summary>
/// Parameters for <see cref="Services.IChannelService.SetAsync"/>.
/// </summary>
/// <param name="Channel">Target ODT channel name, GUID, or alias.</param>
/// <param name="TriggerUpdate">Whether to invoke <c>OfficeC2RClient.exe /update user</c> after updating the registry.</param>
/// <param name="RequireElevation">Whether administrator privileges are required.</param>
/// <param name="ClientFolderOverride">Optional path override containing <c>OfficeC2RClient.exe</c>.</param>
/// <param name="DryRun">When <see langword="true"/>, validates channel and returns planned changes without mutating registry.</param>
public sealed record ChannelRequest(
    string Channel,
    bool TriggerUpdate = true,
    bool RequireElevation = true,
    string? ClientFolderOverride = null,
    bool DryRun = false);
