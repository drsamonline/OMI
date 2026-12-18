namespace Omi.Core.Services;

/// <summary>
/// Metadata describing a built-in OMI installation preset.
/// </summary>
/// <param name="Name">Normalized preset name (for example, <c>full</c>, <c>barebones</c>, <c>custom</c>).</param>
/// <param name="DisplayName">Human-readable preset name.</param>
/// <param name="Description">Short description of the preset behavior.</param>
/// <param name="DefaultExcludeApps">Default <c>ExcludeApp</c> IDs applied by this preset.</param>
public sealed record PresetInfo(
    string Name,
    string DisplayName,
    string Description,
    IReadOnlyList<string> DefaultExcludeApps);
