using System.Collections.ObjectModel;

namespace Omi.Core.Configuration;

/// <summary>
/// Canonical Office Deployment Tool (ODT) <c>ExcludeApp</c> identifiers per <c>plan.md §5.3</c>.
/// </summary>
public static class ExcludeAppIds
{
    /// <summary>Microsoft Access.</summary>
    public const string Access = "Access";

    /// <summary>Microsoft Search in Bing browser extension.</summary>
    public const string Bing = "Bing";

    /// <summary>Microsoft Excel.</summary>
    public const string Excel = "Excel";

    /// <summary>OneDrive for Business (legacy Groove sync client).</summary>
    public const string Groove = "Groove";

    /// <summary>Skype for Business (legacy Lync client).</summary>
    public const string Lync = "Lync";

    /// <summary>Microsoft OneDrive sync client.</summary>
    public const string OneDrive = "OneDrive";

    /// <summary>Microsoft OneNote.</summary>
    public const string OneNote = "OneNote";

    /// <summary>Microsoft Outlook.</summary>
    public const string Outlook = "Outlook";

    /// <summary>Microsoft PowerPoint.</summary>
    public const string PowerPoint = "PowerPoint";

    /// <summary>Microsoft Publisher.</summary>
    public const string Publisher = "Publisher";

    /// <summary>Microsoft Teams.</summary>
    public const string Teams = "Teams";

    /// <summary>Microsoft Word.</summary>
    public const string Word = "Word";

    /// <summary>
    /// All 12 supported ODT <c>ExcludeApp</c> identifiers in canonical alphabetical order.
    /// </summary>
    public static IReadOnlyList<string> All { get; } = new ReadOnlyCollection<string>(
        [
            Access,
            Bing,
            Excel,
            Groove,
            Lync,
            OneDrive,
            OneNote,
            Outlook,
            PowerPoint,
            Publisher,
            Teams,
            Word
        ]);

    private static readonly Dictionary<string, string> CanonicalByLower =
        All.ToDictionary(id => id.ToLowerInvariant(), id => id, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="id"/> matches a supported <c>ExcludeApp</c> identifier.
    /// </summary>
    public static bool IsValid(string? id)
    {
        return !string.IsNullOrWhiteSpace(id) && CanonicalByLower.ContainsKey(id.Trim());
    }

    /// <summary>
    /// Normalizes a case-insensitive <c>ExcludeApp</c> identifier to its canonical PascalCase value.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when <paramref name="id"/> is not a valid ODT <c>ExcludeApp</c> identifier.</exception>
    public static string Normalize(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("ExcludeApp ID cannot be null or whitespace.", nameof(id));
        }

        if (CanonicalByLower.TryGetValue(id.Trim(), out string? canonical))
        {
            return canonical;
        }

        throw new ArgumentException($"Unsupported ExcludeApp ID '{id}'.", nameof(id));
    }
}
