namespace Omi.Core.Native;

/// <summary>
/// Write abstraction over the Windows Registry for testable telemetry and channel operations.
/// </summary>
public interface IRegistryWriter
{
    /// <summary>
    /// Creates or updates a <c>REG_DWORD</c> value under <paramref name="keyPath"/>.
    /// </summary>
    void SetDword(string keyPath, string valueName, int value);

    /// <summary>
    /// Creates or updates a <c>REG_SZ</c> value under <paramref name="keyPath"/>.
    /// </summary>
    void SetString(string keyPath, string valueName, string value);

    /// <summary>
    /// Deletes <paramref name="valueName"/> under <paramref name="keyPath"/> if it exists (idempotent).
    /// </summary>
    void DeleteValue(string keyPath, string valueName);
}
