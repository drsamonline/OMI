using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Omi.Core.Native;

/// <summary>
/// Windows Registry writer supporting <c>HKLM</c> and <c>HKCU</c> 64-bit registry views.
/// </summary>
public sealed class WindowsRegistryWriter : IRegistryWriter
{
    /// <inheritdoc />
    public void SetDword(string keyPath, string valueName, int value)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Windows Registry writes are only supported on Windows.");
        }

        (RegistryKey baseKey, string subKey) = OpenBase64KeyOrThrow(keyPath);
        using (baseKey)
        using (RegistryKey key = baseKey.CreateSubKey(subKey, writable: true))
        {
            key.SetValue(valueName, value, RegistryValueKind.DWord);
        }
    }

    /// <inheritdoc />
    public void SetString(string keyPath, string valueName, string value)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Windows Registry writes are only supported on Windows.");
        }

        (RegistryKey baseKey, string subKey) = OpenBase64KeyOrThrow(keyPath);
        using (baseKey)
        using (RegistryKey key = baseKey.CreateSubKey(subKey, writable: true))
        {
            key.SetValue(valueName, value, RegistryValueKind.String);
        }
    }

    /// <inheritdoc />
    public void DeleteValue(string keyPath, string valueName)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Windows Registry writes are only supported on Windows.");
        }

        (RegistryKey baseKey, string subKey) = OpenBase64KeyOrThrow(keyPath);
        using (baseKey)
        using (RegistryKey? key = baseKey.OpenSubKey(subKey, writable: true))
        {
            key?.DeleteValue(valueName, throwOnMissingValue: false);
        }
    }

    [SupportedOSPlatform("windows")]
    private static (RegistryKey BaseKey, string SubKey) OpenBase64KeyOrThrow(string keyPath)
    {
        if (!RegistryPathHelper.TryParse(keyPath, out RegistryHive hive, out string subKey))
        {
            throw new ArgumentException($"Unsupported registry key path '{keyPath}'.", nameof(keyPath));
        }

        return (RegistryKey.OpenBaseKey(hive, RegistryView.Registry64), subKey);
    }
}
