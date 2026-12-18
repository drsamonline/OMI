using Omi.Core.Models;

namespace Omi.Core.Services;

/// <summary>
/// Validates system readiness before performing Office download, installation, modify, or telemetry changes.
/// </summary>
public interface IPreflightService
{
    /// <summary>
    /// Detects any existing Click-to-Run Office installation from the Windows Registry.
    /// </summary>
    ExistingOfficeInstall DetectExistingInstall();

    /// <summary>
    /// Evaluates all pre-flight checks in <c>plan.md §5.9</c> and returns a detailed <see cref="PreflightReport"/>.
    /// </summary>
    Task<PreflightReport> EvaluateAsync(
        PreflightRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs pre-flight checks and returns a standardized <see cref="OperationResult"/> (<see cref="ExitCode"/> 0, 3, 4, or 5).
    /// </summary>
    Task<OperationResult> RunAsync(
        PreflightRequest request,
        CancellationToken cancellationToken = default);
}
