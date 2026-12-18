namespace Omi.Core.Configuration;

/// <summary>
/// Metadata describing an Office Click-to-Run product identifier.
/// </summary>
/// <param name="Id">ODT <c>Product ID="..."</c> value.</param>
/// <param name="DisplayName">Human-readable suite or standalone product name.</param>
/// <param name="Family">Product family grouping (for example, Microsoft 365, Office 2024, Visio, Project).</param>
/// <param name="IsVolume">Whether this SKU targets volume-licensed LTSC channels rather than retail/M365.</param>
public sealed record ProductInfo(
    string Id,
    string DisplayName,
    string Family,
    bool IsVolume = false);
