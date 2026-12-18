using Omi.Core.Configuration;

namespace Omi.Core.Models;

/// <summary>
/// Input parameters driving <see cref="Services.IInstallService"/>.
/// </summary>
public sealed record InstallRequest(
    ConfigurationModel Configuration,
    string? OperationId = null,
    string? CacheDirectory = null,
    string? FromCacheDirectory = null,
    string? OdtSetupPath = null,
    string? ProxyUrl = null,
    OptimizationMode Optimize = OptimizationMode.Standard,
    bool RequireElevation = true,
    bool CheckNetwork = true,
    bool DownloadOnly = false,
    bool DryRun = false,
    long RequiredFreeBytes = 0,
    IReadOnlyList<DownloadFileEntry>? ManifestFiles = null,
    int DownloadMaxConcurrency = 4,
    int DownloadChunkSizeBytes = 1024 * 1024);
