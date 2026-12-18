using System.Diagnostics;
using System.Security.Principal;

namespace Omi.Core.Native;

/// <summary>
/// Windows host implementation of <see cref="IEnvironmentProbe"/>.
/// </summary>
public sealed class WindowsEnvironmentProbe : IEnvironmentProbe
{
    /// <inheritdoc />
    public bool IsElevated()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        WindowsPrincipal principal = new(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> GetRunningProcessNames()
    {
        List<string> names = [];
        foreach (Process process in Process.GetProcesses())
        {
            try
            {
                names.Add(process.ProcessName);
            }
            catch (InvalidOperationException)
            {
                // Process exited while enumerating.
            }
            finally
            {
                process.Dispose();
            }
        }

        return names
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <inheritdoc />
    public long? GetAvailableFreeBytes(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        string? root = Path.GetPathRoot(Path.GetFullPath(path));
        if (string.IsNullOrWhiteSpace(root))
        {
            return null;
        }

        DriveInfo drive = new(root);
        return drive.IsReady ? drive.AvailableFreeSpace : null;
    }

    /// <inheritdoc />
    public string? GetEnvironmentVariable(string name)
    {
        return string.IsNullOrWhiteSpace(name) ? null : Environment.GetEnvironmentVariable(name);
    }
}
