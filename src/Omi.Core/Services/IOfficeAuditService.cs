using Omi.Core.Models;

namespace Omi.Core.Services;

/// <summary>
/// Deep Office installation, telemetry drift, legacy MSI, and cache/temp clutter analyzer &amp; cleaner.
/// </summary>
public interface IOfficeAuditService
{
    /// <summary>
    /// Runs a read-only deep analysis of Office C2R, legacy MSI remnants, telemetry state, tasks, hosts, and temp clutter.
    /// </summary>
    Task<OfficeAuditReport> AuditAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns a standardized <see cref="OperationResult"/> summarizing the deep audit findings.
    /// </summary>
    Task<OperationResult> RunAuditAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Safely removes temporary OMI/ODT working directories and optional cached <c>setup.exe</c> tools.
    /// </summary>
    Task<OperationResult> CleanLeftoversAsync(
        bool includeOdtToolsCache = false,
        CancellationToken cancellationToken = default);
}
