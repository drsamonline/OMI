using Omi.Core.Models;

namespace Omi.Core.Services;

/// <summary>
/// Idempotent Office telemetry/privacy hardening and revert engine per <c>plan.md §5.5</c> and <c>§9</c>.
/// </summary>
public interface ITelemetryService : IInstallOptimizer
{
    /// <summary>
    /// Applies telemetry/privacy registry entries, scheduled task disables/deletions, and optional hosts block.
    /// </summary>
    Task<OperationResult> ApplyAsync(TelemetryOptions options, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reverts OMI telemetry changes back to defaults per <c>plan.md §9</c>.
    /// </summary>
    Task<OperationResult> RevertAsync(TelemetryOptions options, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns whether the optional monthly <c>OMI Reapply Telemetry</c> scheduled task is currently registered.
    /// </summary>
    Task<bool> IsReapplyTaskScheduledAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Enables or removes the optional monthly <c>OMI Reapply Telemetry</c> scheduled task.
    /// </summary>
    Task<OperationResult> ConfigureReapplyTaskAsync(
        bool enable,
        string? cliExecutablePath = null,
        CancellationToken cancellationToken = default);
}
