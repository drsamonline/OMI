namespace Omi.Core.Models;

/// <summary>
/// Represents a single file entry from an ODT CDN payload manifest to download and verify.
/// </summary>
/// <param name="SourceUri">HTTPS source URL on Microsoft's Office CDN.</param>
/// <param name="RelativePath">Relative output path inside the local cache directory.</param>
/// <param name="ExpectedSize">Optional expected byte length.</param>
/// <param name="ExpectedSha256">Optional lowercase/uppercase hex SHA-256 checksum for verification.</param>
public sealed record DownloadFileEntry(
    Uri SourceUri,
    string RelativePath,
    long? ExpectedSize = null,
    string? ExpectedSha256 = null);
