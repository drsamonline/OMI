namespace Omi.Core.Native;

/// <summary>
/// Abstraction over host environment inspection (elevation, running processes, disk space, environment variables).
/// </summary>
public interface IEnvironmentProbe
{
    /// <summary>Returns <see langword="true"/> when running with Administrator privileges.</summary>
    bool IsElevated();

    /// <summary>Returns distinct currently running process names (without extension).</summary>
    IReadOnlyList<string> GetRunningProcessNames();

    /// <summary>Returns available free space in bytes for the drive containing <paramref name="path"/>, or <see langword="null"/> if unavailable.</summary>
    long? GetAvailableFreeBytes(string path);

    /// <summary>Reads an environment variable value.</summary>
    string? GetEnvironmentVariable(string name);
}
