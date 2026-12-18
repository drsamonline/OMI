using Omi.Core.Configuration;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.StateMachine;

namespace Omi.Core.Services;

/// <summary>
/// Resumable state-machine orchestrator for Office downloads and Click-to-Run installations.
/// </summary>
public sealed class InstallService : IInstallService
{
    private readonly IPreflightService _preflight;
    private readonly IDownloadService _downloader;
    private readonly IOdtService _odt;
    private readonly ICheckpointStore _checkpoints;
    private readonly ILogService _log;
    private readonly IInstallOptimizer? _optimizer;

    /// <summary>
    /// Initializes a new <see cref="InstallService"/>.
    /// </summary>
    public InstallService(
        IPreflightService preflight,
        IDownloadService downloader,
        IOdtService odt,
        ICheckpointStore checkpoints,
        ILogService log,
        IInstallOptimizer? optimizer = null)
    {
        ArgumentNullException.ThrowIfNull(preflight);
        ArgumentNullException.ThrowIfNull(downloader);
        ArgumentNullException.ThrowIfNull(odt);
        ArgumentNullException.ThrowIfNull(checkpoints);
        ArgumentNullException.ThrowIfNull(log);

        _preflight = preflight;
        _downloader = downloader;
        _odt = odt;
        _checkpoints = checkpoints;
        _log = log;
        _optimizer = optimizer;
    }

    /// <inheritdoc />
    public async Task<OperationResult> ExecuteAsync(
        InstallRequest request,
        IProgress<ProgressEvent>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Configuration);

        string opKind = request.DownloadOnly ? "download" : "install";
        string opId = string.IsNullOrWhiteSpace(request.OperationId)
            ? $"{opKind}-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"
            : request.OperationId.Trim();

        OperationContext context = await _checkpoints.LoadAsync(opId, cancellationToken).ConfigureAwait(false)
            ?? new OperationContext
            {
                OperationId = opId,
                OperationType = opKind,
                CacheDirectory = request.CacheDirectory ?? request.FromCacheDirectory
            };

        if (context.State == OperationState.Done && context.IsStepCompleted(OperationState.Done))
        {
            _log.LogInfo($"Operation '{opId}' already completed in prior run.");
            progress?.Report(ProgressEvent.Create(opKind, OperationState.Done, 100, "Operation already completed."));
            return OperationResult.Ok("Operation already completed.", BuildDetails(opId, context));
        }

        try
        {
            // 1. Detect
            progress?.Report(ProgressEvent.Create(opKind, OperationState.Detect, 5, "Detecting existing Office installation..."));
            ExistingOfficeInstall existing = _preflight.DetectExistingInstall();
            if (!context.IsStepCompleted(OperationState.Detect))
            {
                context.MarkStepCompleted(OperationState.Detect);
                await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);
            }

            _log.LogInfo($"[{opId}] Detect: Installed={existing.IsInstalled}, Product={existing.ProductReleaseIds ?? "none"}.");

            // 2. Preflight
            if (!context.IsStepCompleted(OperationState.Preflight))
            {
                progress?.Report(ProgressEvent.Create(opKind, OperationState.Preflight, 15, "Running pre-flight checks..."));
                PreflightRequest preflightReq = new(
                    TargetArch: request.Configuration.Arch,
                    TargetDriveRoot: request.CacheDirectory ?? request.FromCacheDirectory,
                    RequiredFreeBytes: request.RequiredFreeBytes,
                    RequireElevation: request.RequireElevation && !request.DryRun && !request.DownloadOnly,
                    CheckNetwork: request.CheckNetwork && string.IsNullOrWhiteSpace(request.FromCacheDirectory) && !request.DryRun,
                    BlockIfOfficeRunning: !request.DownloadOnly && !request.DryRun,
                    ProxyUrl: request.ProxyUrl);

                OperationResult preflightResult = await _preflight.RunAsync(preflightReq, cancellationToken)
                    .ConfigureAwait(false);

                if (!preflightResult.Success)
                {
                    await MarkFailedAsync(context, preflightResult.Message, cancellationToken).ConfigureAwait(false);
                    return preflightResult;
                }

                context.MarkStepCompleted(OperationState.Preflight);
                await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);
            }

            // 3. Plan
            ConfigurationModel effectiveModel = CloneWithCacheSource(request.Configuration, request.FromCacheDirectory);
            string plannedXml;
            try
            {
                plannedXml = OdtXmlSerializer.Serialize(effectiveModel);
            }
            catch (ArgumentException ex)
            {
                await MarkFailedAsync(context, ex.Message, cancellationToken).ConfigureAwait(false);
                return OperationResult.Fail(ExitCode.BadArgs, ex.Message);
            }

            if (!context.IsStepCompleted(OperationState.Plan))
            {
                progress?.Report(ProgressEvent.Create(opKind, OperationState.Plan, 25, "Planning ODT configuration..."));
                context.PlannedConfigurationXml = plannedXml;
                context.MarkStepCompleted(OperationState.Plan);
                await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);
            }

            if (request.DryRun)
            {
                progress?.Report(ProgressEvent.Create(opKind, OperationState.Done, 100, "Dry-run plan complete."));
                Dictionary<string, string> dryDetails = BuildDetails(opId, context);
                dryDetails["DryRun"] = "true";
                return OperationResult.Ok("Dry-run completed without making changes.", dryDetails);
            }

            // 4. Download (skipped if installing from cache or already completed in checkpoint)
            bool skipDownload = !string.IsNullOrWhiteSpace(request.FromCacheDirectory)
                || context.IsStepCompleted(OperationState.Download);

            if (skipDownload)
            {
                _log.LogInfo($"[{opId}] Skipping Download step (cached or already checkpointed).");
            }
            else
            {
                progress?.Report(ProgressEvent.Create(opKind, OperationState.Download, 30, "Downloading Office payload..."));

                OperationResult downloadResult = await RunDownloadStepAsync(
                    request,
                    effectiveModel,
                    opKind,
                    progress,
                    cancellationToken).ConfigureAwait(false);

                if (!downloadResult.Success)
                {
                    await MarkFailedAsync(context, downloadResult.Message, cancellationToken).ConfigureAwait(false);
                    return downloadResult;
                }

                context.MarkStepCompleted(OperationState.Download);
                await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);
            }

            if (request.DownloadOnly)
            {
                context.MarkStepCompleted(OperationState.Done);
                await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);
                progress?.Report(ProgressEvent.Create(opKind, OperationState.Done, 100, "Download complete."));
                return OperationResult.Ok("Download completed.", BuildDetails(opId, context));
            }

            // 5. Install
            if (!context.IsStepCompleted(OperationState.Install))
            {
                progress?.Report(ProgressEvent.Create(opKind, OperationState.Install, 65, "Installing Office via ODT..."));
                OperationResult installResult = await _odt.RunConfigureAsync(
                    effectiveModel,
                    request.OdtSetupPath,
                    request.ProxyUrl,
                    cancellationToken).ConfigureAwait(false);

                if (!installResult.Success)
                {
                    await MarkFailedAsync(context, installResult.Message, cancellationToken).ConfigureAwait(false);
                    return installResult;
                }

                context.MarkStepCompleted(OperationState.Install);
                await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);
            }

            // 6. Optimize
            if (request.Optimize != OptimizationMode.None && !context.IsStepCompleted(OperationState.Optimize))
            {
                progress?.Report(ProgressEvent.Create(opKind, OperationState.Optimize, 85, $"Applying {request.Optimize} optimizations..."));
                if (_optimizer is not null)
                {
                    OperationResult optResult = await _optimizer.ApplyAsync(request.Optimize, cancellationToken)
                        .ConfigureAwait(false);
                    if (!optResult.Success)
                    {
                        await MarkFailedAsync(context, optResult.Message, cancellationToken).ConfigureAwait(false);
                        return optResult;
                    }
                }
                else
                {
                    _log.LogWarn($"[{opId}] No optimizer registered; skipping telemetry strip.");
                }

                context.MarkStepCompleted(OperationState.Optimize);
                await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);
            }

            // 7. Verify
            if (!context.IsStepCompleted(OperationState.Verify))
            {
                progress?.Report(ProgressEvent.Create(opKind, OperationState.Verify, 95, "Verifying installed Office state..."));
                ExistingOfficeInstall verified = _preflight.DetectExistingInstall();
                if (!verified.IsInstalled)
                {
                    const string verifyError = "Post-install verification failed: Office Click-to-Run installation was not detected.";
                    await MarkFailedAsync(context, verifyError, cancellationToken).ConfigureAwait(false);
                    return OperationResult.Fail(ExitCode.VerificationMismatch, verifyError, BuildDetails(opId, context));
                }

                context.MarkStepCompleted(OperationState.Verify);
                await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);
            }

            // 8. Done
            context.MarkStepCompleted(OperationState.Done);
            context.LastError = null;
            await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);

            progress?.Report(ProgressEvent.Create(opKind, OperationState.Done, 100, "Office installation completed."));
            _log.LogInfo($"[{opId}] Operation completed successfully.");

            return OperationResult.Ok("Office installation completed.", BuildDetails(opId, context));
        }
        catch (OperationCanceledException)
        {
            context.State = OperationState.Cancelled;
            context.LastError = "Operation cancelled.";
            context.UpdatedUtc = DateTimeOffset.UtcNow;
            await _checkpoints.SaveAsync(context, CancellationToken.None).ConfigureAwait(false);
            _log.LogWarn($"[{opId}] Operation cancelled at checkpoint.");
            throw;
        }
    }

    private async Task<OperationResult> RunDownloadStepAsync(
        InstallRequest request,
        ConfigurationModel model,
        string opKind,
        IProgress<ProgressEvent>? progress,
        CancellationToken cancellationToken)
    {
        if (request.ManifestFiles is { Count: > 0 })
        {
            string cacheDir = string.IsNullOrWhiteSpace(request.CacheDirectory)
                ? Path.Combine(Path.GetTempPath(), "omi-cache")
                : request.CacheDirectory.Trim();

            IProgress<DownloadProgress> dlProgress = new Progress<DownloadProgress>(dp =>
            {
                int pct = dp.BytesTotal > 0
                    ? 30 + (int)Math.Clamp(dp.BytesDone * 30L / dp.BytesTotal, 0, 30)
                    : 30;
                progress?.Report(ProgressEvent.Create(
                    opKind,
                    OperationState.Download,
                    pct,
                    dp.Message,
                    dp.BytesDone,
                    dp.BytesTotal,
                    dp.SubStep));
            });

            DownloadRequest dlReq = new(
                Files: request.ManifestFiles,
                DestinationDirectory: cacheDir,
                MaxConcurrency: request.DownloadMaxConcurrency,
                ChunkSizeBytes: request.DownloadChunkSizeBytes,
                ProxyUrl: request.ProxyUrl);

            return await _downloader.DownloadAsync(dlReq, dlProgress, cancellationToken).ConfigureAwait(false);
        }

        ConfigurationModel downloadModel = CloneWithCacheSource(model, request.CacheDirectory);
        return await _odt.RunDownloadAsync(
            downloadModel,
            request.OdtSetupPath,
            request.ProxyUrl,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task MarkFailedAsync(
        OperationContext context,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        context.State = OperationState.Failed;
        context.LastError = errorMessage;
        context.UpdatedUtc = DateTimeOffset.UtcNow;
        await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);
    }

    private static ConfigurationModel CloneWithCacheSource(ConfigurationModel source, string? cachePath)
    {
        ConfigurationModel copy = new()
        {
            ConfigurationId = source.ConfigurationId,
            Product = source.Product,
            Arch = source.Arch,
            Languages = [.. source.Languages],
            MatchOsFallback = source.MatchOsFallback,
            Channel = source.Channel,
            ExcludeApps = [.. source.ExcludeApps],
            SourcePath = string.IsNullOrWhiteSpace(cachePath) ? source.SourcePath : cachePath.Trim(),
            AllowCdnFallback = source.AllowCdnFallback,
            MigrateArch = source.MigrateArch,
            UpdatesEnabled = source.UpdatesEnabled,
            DisplayLevel = source.DisplayLevel,
            AcceptEula = source.AcceptEula,
            LoggingLevel = source.LoggingLevel,
            LoggingPath = source.LoggingPath,
            SharedComputerLicensing = source.SharedComputerLicensing,
            PinIconsToTaskbar = source.PinIconsToTaskbar,
            SclCacheOverride = source.SclCacheOverride,
            RemoveAll = source.RemoveAll,
            RemoveMsi = source.RemoveMsi,
            TargetVersion = source.TargetVersion,
            ForceAppShutdown = source.ForceAppShutdown
        };
        return copy;
    }

    private static Dictionary<string, string> BuildDetails(string opId, OperationContext context)
    {
        Dictionary<string, string> details = new(StringComparer.Ordinal)
        {
            ["OperationId"] = opId,
            ["State"] = context.State.ToString(),
            ["CompletedSteps"] = string.Join(",", context.CompletedSteps)
        };

        if (!string.IsNullOrWhiteSpace(context.PlannedConfigurationXml))
        {
            details["PlannedConfigurationXml"] = context.PlannedConfigurationXml;
        }

        return details;
    }
}
