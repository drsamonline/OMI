namespace Omi.Core.Models;

/// <summary>
/// Parameters for <see cref="Services.IDownloadService.DownloadAsync"/>.
/// </summary>
/// <param name="Files">Manifest entries to download.</param>
/// <param name="DestinationDirectory">Target local cache directory.</param>
/// <param name="MaxConcurrency">Maximum concurrent HTTP range/file workers (minimum 1).</param>
/// <param name="ChunkSizeBytes">Byte size of each resumable chunk (default 1 MiB).</param>
/// <param name="ProxyUrl">Optional explicit proxy URL; falls back to <c>HTTPS_PROXY</c>.</param>
/// <param name="Timeout">Optional per-request HTTP timeout.</param>
public sealed record DownloadRequest(
    IReadOnlyList<DownloadFileEntry> Files,
    string DestinationDirectory,
    int MaxConcurrency = 4,
    int ChunkSizeBytes = 1024 * 1024,
    string? ProxyUrl = null,
    TimeSpan? Timeout = null);
