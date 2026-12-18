using Omi.Core.Models;
using Omi.Core.StateMachine;

namespace Omi.Core.Services;

/// <summary>
/// Orchestrates resumable Office Click-to-Run download and installation via the OMI state machine.
/// </summary>
public interface IInstallService
{
    /// <summary>
    /// Executes or resumes an Office installation/download operation through
    /// <c>Detect → Preflight → Plan → Download → Install → Optimize → Verify → Done</c>.
    /// </summary>
    Task<OperationResult> ExecuteAsync(
        InstallRequest request,
        IProgress<ProgressEvent>? progress = null,
        CancellationToken cancellationToken = default);
}
