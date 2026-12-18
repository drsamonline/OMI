using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Omi.Core.Native;

/// <summary>
/// Shared filesystem path resolution, atomic JSON persistence, and best-effort cleanup helpers for <c>Omi.Core</c>.
/// </summary>
public static class OmiPaths
{
    /// <summary>
    /// Resolves <c>%LOCALAPPDATA%\OMI\&lt;subfolder&gt;</c> (falling back to temp if LocalApplicationData is unavailable).
    /// </summary>
    public static string GetLocalAppDataDirectory(string subfolder)
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            localAppData = Path.GetTempPath();
        }

        return Path.Combine(localAppData, "OMI", subfolder);
    }

    /// <summary>
    /// Best-effort file deletion ignoring I/O and permission errors.
    /// </summary>
    public static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup of temp/partial file.
        }
        catch (UnauthorizedAccessException)
        {
            // Ignore locked or protected file during cleanup.
        }
    }

    /// <summary>
    /// Best-effort recursive directory deletion ignoring I/O and permission errors.
    /// </summary>
    public static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup.
        }
        catch (UnauthorizedAccessException)
        {
            // Ignore locked directory during cleanup.
        }
    }

    internal static async Task WriteAtomicJsonAsync<T>(
        string targetPath,
        T value,
        JsonTypeInfo<T> jsonTypeInfo,
        CancellationToken cancellationToken = default)
    {
        string? directory = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (FileStream fs = new(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await JsonSerializer.SerializeAsync(fs, value, jsonTypeInfo, cancellationToken).ConfigureAwait(false);
            }

            File.Move(tempPath, targetPath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tempPath);
            throw;
        }
    }

    internal static string ResolveContainedPath(string rootDir, string relativePath, string paramName)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            throw new ArgumentException("Path segment cannot be empty.", paramName);
        }

        string fullRoot = Path.GetFullPath(rootDir);
        string combined = Path.GetFullPath(Path.Combine(fullRoot, relativePath.Trim()));
        string normalizedRoot = fullRoot.EndsWith(Path.DirectorySeparatorChar)
            ? fullRoot
            : fullRoot + Path.DirectorySeparatorChar;

        if (!combined.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"Unsafe path '{relativePath}' escapes target directory.", paramName);
        }

        return combined;
    }

    internal static string SanitizeFileNameSegment(string raw, bool replaceDotsAndSlashes, bool lowercase)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string trimmed = raw.Trim();
        StringBuilder sb = new(trimmed.Length);

        foreach (char c in trimmed)
        {
            bool replace = invalid.Contains(c)
                || char.IsWhiteSpace(c)
                || (replaceDotsAndSlashes && (c == '.' || c == '/' || c == '\\'));

            sb.Append(replace ? '-' : (lowercase ? char.ToLowerInvariant(c) : c));
        }

        return sb.ToString().Trim('-');
    }

    /// <summary>
    /// Formats a byte count cleanly for UI and CLI summaries (e.g. <c>512 B</c>, <c>42 KB</c>, <c>1.5 MB</c>).
    /// </summary>
    public static string FormatByteSize(long bytes)
    {
        if (bytes >= 1024L * 1024L)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024.0 * 1024.0):F1} MB");
        }

        if (bytes >= 1024L)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0:F0} KB");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{Math.Max(0, bytes)} B");
    }
}
