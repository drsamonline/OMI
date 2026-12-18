namespace Omi.Core.Configuration;

/// <summary>
/// Metadata describing a Microsoft Office Click-to-Run update channel.
/// </summary>
/// <param name="Id">Canonical OMI identifier (for primary channels, matches <see cref="OdtValue"/>).</param>
/// <param name="OdtValue">Value written to ODT <c>Channel="..."</c> and <c>UpdateChannel</c> registry entries.</param>
/// <param name="DisplayName">Human-readable channel title.</param>
/// <param name="UpdateChannelId">Authoritative Click-to-Run GUID written to <c>UpdateChannelId</c>.</param>
/// <param name="CdnBaseUrl">Microsoft Office CDN base URL for this channel.</param>
/// <param name="Category">Channel lifecycle category.</param>
/// <param name="Aliases">Legacy or alternate identifiers that resolve to this channel.</param>
public sealed record ChannelInfo(
    string Id,
    string OdtValue,
    string DisplayName,
    string UpdateChannelId,
    string CdnBaseUrl,
    ChannelCategory Category,
    IReadOnlyList<string> Aliases);
