namespace Omi.Core.Models;

/// <summary>
/// Resumable chunk state persisted for a single manifest file.
/// </summary>
public sealed class DownloadFileState
{
    /// <summary>Relative path of the file inside the cache directory.</summary>
    public string RelativePath { get; set; } = string.Empty;

    /// <summary>Total byte length of the target file.</summary>
    public long TotalBytes { get; set; }

    /// <summary>Chunk size in bytes used when dividing the file.</summary>
    public int ChunkSizeBytes { get; set; }

    /// <summary>Sorted zero-based indices of completed chunks.</summary>
    public List<int> CompletedChunks { get; set; } = [];

    /// <summary>Whether the entire file has finished downloading and passed SHA-256 verification.</summary>
    public bool Verified { get; set; }
}
