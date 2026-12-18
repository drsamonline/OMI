using System.Text.Json;
using Omi.Core.Configuration;
using Omi.Core.Native;
using Omi.Core.Serialization;

namespace Omi.Core.Services;

/// <summary>
/// Persists and reloads user-saved OMI installation presets as JSON under <c>%LOCALAPPDATA%\OMI\presets</c>.
/// </summary>
public sealed class UserPresetStore
{
    private readonly string _presetsDirectory;

    /// <summary>
    /// Initializes a new <see cref="UserPresetStore"/>.
    /// </summary>
    public UserPresetStore(string? presetsDirectory = null)
    {
        _presetsDirectory = string.IsNullOrWhiteSpace(presetsDirectory)
            ? GetDefaultPresetsDirectory()
            : Path.GetFullPath(presetsDirectory.Trim());
    }

    /// <summary>
    /// Returns the default OMI user presets directory (<c>%LOCALAPPDATA%\OMI\presets</c>).
    /// </summary>
    public static string GetDefaultPresetsDirectory() => OmiPaths.GetLocalAppDataDirectory("presets");

    /// <summary>
    /// Saves <paramref name="model"/> under <paramref name="name"/> as JSON atomically.
    /// </summary>
    public async Task<string> SaveAsync(
        string name,
        ConfigurationModel model,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(model);

        string safeName = SanitizeName(name);
        Directory.CreateDirectory(_presetsDirectory);

        string path = OmiPaths.ResolveContainedPath(_presetsDirectory, $"{safeName}.json", nameof(name));
        await OmiPaths.WriteAtomicJsonAsync(path, model, OmiJsonContext.Default.ConfigurationModel, cancellationToken)
            .ConfigureAwait(false);
        return path;
    }

    /// <summary>
    /// Loads a saved preset JSON by <paramref name="name"/>, or returns <see langword="null"/> if absent.
    /// </summary>
    public async Task<ConfigurationModel?> LoadAsync(string name, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        string path = Path.Combine(_presetsDirectory, $"{SanitizeName(name)}.json");
        if (!File.Exists(path))
        {
            return null;
        }

        await using FileStream fs = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return await JsonSerializer.DeserializeAsync(fs, OmiJsonContext.Default.ConfigurationModel, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Lists saved preset names.
    /// </summary>
    public IReadOnlyList<string> ListNames()
    {
        if (!Directory.Exists(_presetsDirectory))
        {
            return [];
        }

        return Directory.EnumerateFiles(_presetsDirectory, "*.json", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileNameWithoutExtension)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n ?? string.Empty)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string SanitizeName(string name)
    {
        string cleaned = OmiPaths.SanitizeFileNameSegment(name, replaceDotsAndSlashes: true, lowercase: false);
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            throw new ArgumentException("Preset name contains no valid characters.", nameof(name));
        }

        return cleaned;
    }
}
