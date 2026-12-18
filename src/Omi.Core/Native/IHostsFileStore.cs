namespace Omi.Core.Native;

/// <summary>
/// Abstraction over reading and atomically updating the Windows <c>hosts</c> file.
/// </summary>
public interface IHostsFileStore
{
    /// <summary>Full path to the target <c>hosts</c> file.</summary>
    string HostsFilePath { get; }

    /// <summary>Reads the current <c>hosts</c> file content (or empty string if absent).</summary>
    Task<string> ReadAsync(CancellationToken cancellationToken = default);

    /// <summary>Atomically writes <paramref name="content"/> to the <c>hosts</c> file.</summary>
    Task WriteAtomicAsync(string content, CancellationToken cancellationToken = default);
}
