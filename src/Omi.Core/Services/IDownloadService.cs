using Omi.Core.Models;

namespace Omi.Core.Services;

/// <summary>
/// Downloads and verifies Office Click-to-Run payload files with multi-threaded chunking and checkpointed resume.
/// </summary>
public interface IDownloadService
{
    /// <summary>
    /// Downloads every entry in <paramref name="request"/> into <see cref="DownloadRequest.DestinationDirectory"/>,
    /// resuming from any persisted chunk map and verifying SHA-256 digests.
    /// </summary>
    Task<OperationResult> DownloadAsync(
        DownloadRequest request,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
