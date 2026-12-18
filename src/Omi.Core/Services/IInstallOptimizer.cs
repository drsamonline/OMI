using Omi.Core.Models;

namespace Omi.Core.Services;

/// <summary>
/// Abstraction allowing <see cref="IInstallService"/> to apply post-install telemetry/privacy patches
/// without coupling directly to the full telemetry engine implementation.
/// </summary>
public interface IInstallOptimizer
{
    /// <summary>
    /// Applies post-install optimizations corresponding to <paramref name="mode"/>.
    /// </summary>
    Task<OperationResult> ApplyAsync(OptimizationMode mode, CancellationToken cancellationToken = default);
}
