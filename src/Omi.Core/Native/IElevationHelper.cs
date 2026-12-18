namespace Omi.Core.Native;

/// <summary>
/// Checks Administrator elevation and optionally re-launches the current process elevated.
/// </summary>
public interface IElevationHelper
{
    /// <summary>Returns <see langword="true"/> if the current process is elevated.</summary>
    bool IsElevated();

    /// <summary>
    /// Ensures the current process is elevated; if not and <paramref name="noElevate"/> is <see langword="false"/>,
    /// attempts a single UAC <c>runas</c> re-launch and returns the child exit code (or <c>4</c> if declined).
    /// </summary>
    int? EnsureElevatedOrRelaunch(IReadOnlyList<string> args, bool noElevate);
}
