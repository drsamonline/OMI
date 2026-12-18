using Omi.Core.Models;
using Omi.Core.StateMachine;

namespace Omi.Core.Services;

/// <summary>
/// Modifies or uninstalls an existing Click-to-Run Office installation in place via ODT.
/// </summary>
public interface IModifyService
{
    /// <summary>
    /// Adds/removes Office apps and/or switches channels on an existing installation,
    /// rolling back to the previous <c>configuration.xml</c> if ODT fails.
    /// </summary>
    Task<OperationResult> ModifyAsync(
        ModifyRequest request,
        IProgress<ProgressEvent>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Uninstalls Click-to-Run Office cleanly using ODT <c>&lt;Remove All="TRUE" /&gt;</c>.
    /// </summary>
    Task<OperationResult> UninstallAsync(
        bool all = true,
        bool forceAppShutdown = true,
        bool requireElevation = true,
        string? odtSetupPath = null,
        string? proxyUrl = null,
        bool dryRun = false,
        IProgress<ProgressEvent>? progress = null,
        CancellationToken cancellationToken = default);
}
