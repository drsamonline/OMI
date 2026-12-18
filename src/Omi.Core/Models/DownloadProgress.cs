namespace Omi.Core.Models;

/// <summary>
/// Incremental progress snapshot emitted by <see cref="Services.IDownloadService"/>.
/// </summary>
/// <param name="SubStep">Active file or chunk step identifier.</param>
/// <param name="BytesDone">Total bytes completed across the batch so far.</param>
/// <param name="BytesTotal">Total known bytes across the batch.</param>
/// <param name="CompletedFiles">Number of fully verified files.</param>
/// <param name="TotalFiles">Total number of manifest files.</param>
/// <param name="Message">Human-readable progress description.</param>
public sealed record DownloadProgress(
    string SubStep,
    long BytesDone,
    long BytesTotal,
    int CompletedFiles,
    int TotalFiles,
    string Message);
