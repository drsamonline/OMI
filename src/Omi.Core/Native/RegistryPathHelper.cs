using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Omi.Core.Native;

/// <summary>
/// Shared Windows Registry hive-path parser (<c>HKLM\...</c> / <c>HKCU\...</c>).
/// </summary>
internal static class RegistryPathHelper
{
    [SupportedOSPlatform("windows")]
    public static bool TryParse(string keyPath, out RegistryHive hive, out string subKey)
    {
        hive = RegistryHive.LocalMachine;
        subKey = string.Empty;

        if (string.IsNullOrWhiteSpace(keyPath))
        {
            return false;
        }

        int split = keyPath.IndexOf('\\', StringComparison.Ordinal);
        if (split <= 0 || split >= keyPath.Length - 1)
        {
            return false;
        }

        string prefix = keyPath[..split].Trim().ToUpperInvariant();
        subKey = keyPath[(split + 1)..].Trim();

        switch (prefix)
        {
            case "HKLM" or "HKEY_LOCAL_MACHINE":
                hive = RegistryHive.LocalMachine;
                return true;
            case "HKCU" or "HKEY_CURRENT_USER":
                hive = RegistryHive.CurrentUser;
                return true;
            default:
                return false;
        }
    }
}
