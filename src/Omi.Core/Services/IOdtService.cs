using Omi.Core.Configuration;
using Omi.Core.Models;

namespace Omi.Core.Services;

/// <summary>
/// Manages Microsoft Office Deployment Tool (<c>setup.exe</c>) acquisition and XML-driven execution.
/// </summary>
public interface IOdtService
{
    /// <summary>
    /// Locates an existing <c>setup.exe</c> or fetches it from Microsoft's official Office CDN.
    /// </summary>
    Task<OperationResult> EnsureOdtSetupAsync(
        string? explicitSetupPath = null,
        string? proxyUrl = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes <c>configuration.xml</c> from <paramref name="model"/> and executes <c>setup.exe /download</c>.
    /// </summary>
    Task<OperationResult> RunDownloadAsync(
        ConfigurationModel model,
        string? explicitSetupPath = null,
        string? proxyUrl = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes <c>configuration.xml</c> from <paramref name="model"/> and executes <c>setup.exe /configure</c>.
    /// </summary>
    Task<OperationResult> RunConfigureAsync(
        ConfigurationModel model,
        string? explicitSetupPath = null,
        string? proxyUrl = null,
        CancellationToken cancellationToken = default);
}
