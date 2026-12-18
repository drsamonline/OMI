using Omi.Core.Models;

namespace Omi.Core.Services;

/// <summary>
/// Detects existing Click-to-Run Office installations and excluded application lists.
/// </summary>
public interface IDetectService
{
    /// <summary>
    /// Reads the current Click-to-Run installation state from the Windows Registry.
    /// </summary>
    ExistingOfficeInstall Detect();

    /// <summary>
    /// Reads the currently excluded <c>ExcludeApp</c> IDs for the given (or primary) installed product.
    /// </summary>
    IReadOnlyList<string> GetExcludedApps(string? productId = null);

    /// <summary>
    /// Returns a standardized <see cref="OperationResult"/> describing the detected installation state.
    /// </summary>
    OperationResult GetStatus();
}
