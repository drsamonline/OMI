namespace Omi.Core.Models;

/// <summary>
/// Atomic JSON checkpoint tracking resumable chunk state for a download cache directory.
/// </summary>
public sealed class DownloadChunkMap
{
    /// <summary>Schema version of the persisted chunk map.</summary>
    public int Version { get; set; } = 1;

    /// <summary>UTC timestamp of the last persisted update.</summary>
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Per-file download state keyed by normalized relative path.</summary>
    public Dictionary<string, DownloadFileState> Files { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
