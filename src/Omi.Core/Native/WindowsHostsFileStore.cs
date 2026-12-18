using System.Text;

namespace Omi.Core.Native;

/// <summary>
/// Reads and atomically writes <c>%SystemRoot%\System32\drivers\etc\hosts</c> (or an injected override path).
/// </summary>
public sealed class WindowsHostsFileStore : IHostsFileStore
{
    /// <summary>
    /// Initializes a new <see cref="WindowsHostsFileStore"/>.
    /// </summary>
    /// <param name="hostsFilePath">Optional override path for testing.</param>
    public WindowsHostsFileStore(string? hostsFilePath = null)
    {
        HostsFilePath = string.IsNullOrWhiteSpace(hostsFilePath)
            ? GetDefaultHostsPath()
            : Path.GetFullPath(hostsFilePath.Trim());
    }

    /// <inheritdoc />
    public string HostsFilePath { get; }

    /// <summary>
    /// Resolves the standard Windows <c>hosts</c> file path.
    /// </summary>
    public static string GetDefaultHostsPath()
    {
        string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
        if (string.IsNullOrWhiteSpace(sysDir))
        {
            sysDir = @"C:\Windows\System32";
        }

        return Path.Combine(sysDir, "drivers", "etc", "hosts");
    }

    /// <inheritdoc />
    public async Task<string> ReadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(HostsFilePath))
        {
            return string.Empty;
        }

        return await File.ReadAllTextAsync(HostsFilePath, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task WriteAtomicAsync(string content, CancellationToken cancellationToken = default)
    {
        string? directory = Path.GetDirectoryName(HostsFilePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = HostsFilePath + $".{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllTextAsync(
                tempPath,
                content ?? string.Empty,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                cancellationToken).ConfigureAwait(false);

            File.Move(tempPath, HostsFilePath, overwrite: true);
        }
        catch
        {
            OmiPaths.TryDeleteFile(tempPath);
            throw;
        }
    }
}
