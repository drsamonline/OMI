using System.Globalization;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Omi.Core.Native;

/// <summary>
/// Windows implementation of <see cref="IRegistryReader"/> supporting <c>HKLM</c> and <c>HKCU</c> paths.
/// </summary>
public sealed class WindowsRegistryReader : IRegistryReader
{
    /// <inheritdoc />
    public bool KeyExists(string keyPath)
    {
        if (!OperatingSystem.IsWindows() || !RegistryPathHelper.TryParse(keyPath, out RegistryHive hive, out string subKey))
        {
            return false;
        }

        using RegistryKey? root = OpenHive64Then32(hive, subKey);
        return root is not null;
    }

    /// <inheritdoc />
    public string? GetString(string keyPath, string valueName)
    {
        if (!OperatingSystem.IsWindows() || !RegistryPathHelper.TryParse(keyPath, out RegistryHive hive, out string subKey))
        {
            return null;
        }

        using RegistryKey? key = OpenHive64Then32(hive, subKey);
        object? raw = key?.GetValue(valueName);
        return raw switch
        {
            null => null,
            string s => s,
            _ => Convert.ToString(raw, CultureInfo.InvariantCulture)
        };
    }

    /// <inheritdoc />
    public int? GetDword(string keyPath, string valueName)
    {
        if (!OperatingSystem.IsWindows() || !RegistryPathHelper.TryParse(keyPath, out RegistryHive hive, out string subKey))
        {
            return null;
        }

        using RegistryKey? key = OpenHive64Then32(hive, subKey);
        object? raw = key?.GetValue(valueName);
        return raw switch
        {
            int i => i,
            long l => checked((int)l),
            string s when int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) => parsed,
            _ => null
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<string> GetSubKeyNames(string keyPath)
    {
        if (!OperatingSystem.IsWindows() || !RegistryPathHelper.TryParse(keyPath, out RegistryHive hive, out string subKey))
        {
            return [];
        }

        using RegistryKey? key = OpenHive64Then32(hive, subKey);
        return key is null ? [] : key.GetSubKeyNames();
    }

    [SupportedOSPlatform("windows")]
    private static RegistryKey? OpenHive64Then32(RegistryHive hive, string subKey)
    {
        using RegistryKey base64 = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        RegistryKey? key = base64.OpenSubKey(subKey, writable: false);
        if (key is not null)
        {
            return key;
        }

        using RegistryKey base32 = RegistryKey.OpenBaseKey(hive, RegistryView.Registry32);
        return base32.OpenSubKey(subKey, writable: false);
    }
}
