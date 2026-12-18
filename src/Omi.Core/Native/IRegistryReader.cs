namespace Omi.Core.Native;

/// <summary>
/// Read-only abstraction over the Windows Registry for testable detection, audit, and pre-flight checks.
/// </summary>
public interface IRegistryReader
{
    /// <summary>
    /// Returns <see langword="true"/> if the registry key at <paramref name="keyPath"/> exists.
    /// </summary>
    bool KeyExists(string keyPath);

    /// <summary>
    /// Reads a string value (<c>REG_SZ</c> / <c>REG_EXPAND_SZ</c>) from <paramref name="keyPath"/>.
    /// </summary>
    string? GetString(string keyPath, string valueName);

    /// <summary>
    /// Reads a 32-bit integer value (<c>REG_DWORD</c>) from <paramref name="keyPath"/>.
    /// </summary>
    int? GetDword(string keyPath, string valueName);

    /// <summary>
    /// Lists immediate subkey names beneath <paramref name="keyPath"/>.
    /// </summary>
    IReadOnlyList<string> GetSubKeyNames(string keyPath) => [];
}
