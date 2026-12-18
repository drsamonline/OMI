using Omi.Core.Configuration;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.StateMachine;

namespace Omi.Core.Services;

/// <summary>
/// Performs in-place Click-to-Run app additions/removals with checkpointed rollback and ODT uninstall.
/// </summary>
public sealed class ModifyService : IModifyService
{
    private readonly IDetectService _detect;
    private readonly IPreflightService _preflight;
    private readonly IOdtService _odt;
    private readonly IChannelService _channels;
    private readonly ICheckpointStore _checkpoints;
    private readonly ILogService _log;
    private readonly IInstallOptimizer? _optimizer;

    /// <summary>
    /// Initializes a new <see cref="ModifyService"/>.
    /// </summary>
    public ModifyService(
        IDetectService detect,
        IPreflightService preflight,
        IOdtService odt,
        IChannelService channels,
        ICheckpointStore checkpoints,
        ILogService log,
        IInstallOptimizer? optimizer = null)
    {
        ArgumentNullException.ThrowIfNull(detect);
        ArgumentNullException.ThrowIfNull(preflight);
        ArgumentNullException.ThrowIfNull(odt);
        ArgumentNullException.ThrowIfNull(channels);
        ArgumentNullException.ThrowIfNull(checkpoints);
        ArgumentNullException.ThrowIfNull(log);

        _detect = detect;
        _preflight = preflight;
        _odt = odt;
        _channels = channels;
        _checkpoints = checkpoints;
        _log = log;
        _optimizer = optimizer;
    }

    /// <inheritdoc />
    public async Task<OperationResult> ModifyAsync(
        ModifyRequest request,
        IProgress<ProgressEvent>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        string opId = string.IsNullOrWhiteSpace(request.OperationId)
            ? $"modify-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"
            : request.OperationId.Trim();

        progress?.Report(ProgressEvent.Create("modify", OperationState.Detect, 10, "Detecting installed Office configuration..."));
        ExistingOfficeInstall existing = _detect.Detect();
        if (!existing.IsInstalled)
        {
            return OperationResult.Fail(ExitCode.OfficeNotInstalled, "No Click-to-Run Office installation detected.");
        }

        if (!TryNormalizeApps(request.AddApps, out List<string> addApps, out string? addError))
        {
            return OperationResult.Fail(ExitCode.BadArgs, addError ?? "Invalid --add app ID.");
        }

        if (!TryNormalizeApps(request.RemoveApps, out List<string> removeApps, out string? removeError))
        {
            return OperationResult.Fail(ExitCode.BadArgs, removeError ?? "Invalid --remove app ID.");
        }

        HashSet<string> overlap = new(addApps, StringComparer.OrdinalIgnoreCase);
        overlap.IntersectWith(removeApps);
        if (overlap.Count > 0)
        {
            return OperationResult.Fail(
                ExitCode.BadArgs,
                $"App(s) cannot appear in both add and remove lists: {string.Join(", ", overlap)}.");
        }

        ChannelInfo? targetChannel = null;
        if (!string.IsNullOrWhiteSpace(request.Channel))
        {
            targetChannel = ProductCatalog.FindChannel(request.Channel);
            if (targetChannel is null)
            {
                return OperationResult.Fail(ExitCode.BadArgs, $"Unknown Office update channel '{request.Channel}'.");
            }
        }

        progress?.Report(ProgressEvent.Create("modify", OperationState.Preflight, 25, "Running pre-flight checks..."));
        OperationResult preflightResult = await _preflight.RunAsync(
            new PreflightRequest(
                TargetArch: existing.Arch,
                RequireElevation: request.RequireElevation && !request.DryRun,
                CheckNetwork: !request.DryRun,
                BlockIfOfficeRunning: !request.DryRun,
                ProxyUrl: request.ProxyUrl),
            cancellationToken).ConfigureAwait(false);

        if (!preflightResult.Success)
        {
            return preflightResult;
        }

        progress?.Report(ProgressEvent.Create("modify", OperationState.Plan, 40, "Building delta ODT configuration..."));
        string primaryProduct = existing.ProductReleaseIds?
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault() ?? ProductCatalog.DefaultProductId;

        IReadOnlyList<string> currentExcluded = _detect.GetExcludedApps(primaryProduct);
        string currentChannel = existing.Channel ?? ProductCatalog.DefaultChannel;
        string currentArch = existing.Arch ?? ProductCatalog.DefaultArch;

        ConfigurationModel previousModel = BuildConfiguration(primaryProduct, currentArch, currentChannel, currentExcluded);
        string previousXml = OdtXmlSerializer.Serialize(previousModel);

        HashSet<string> targetExcludeSet = new(currentExcluded, StringComparer.OrdinalIgnoreCase);
        foreach (string app in addApps)
        {
            targetExcludeSet.Remove(app);
        }

        foreach (string app in removeApps)
        {
            targetExcludeSet.Add(app);
        }

        List<string> targetExcludes = targetExcludeSet.OrderBy(a => a, StringComparer.Ordinal).ToList();
        string targetChannelValue = targetChannel?.OdtValue ?? currentChannel;
        ConfigurationModel targetModel = BuildConfiguration(primaryProduct, currentArch, targetChannelValue, targetExcludes);
        string targetXml = OdtXmlSerializer.Serialize(targetModel);

        OperationContext context = new()
        {
            OperationId = opId,
            OperationType = "modify",
            PreviousConfigurationXml = previousXml,
            PlannedConfigurationXml = targetXml
        };
        context.MarkStepCompleted(OperationState.Detect);
        context.MarkStepCompleted(OperationState.Preflight);
        context.MarkStepCompleted(OperationState.Plan);
        await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);

        if (request.DryRun)
        {
            progress?.Report(ProgressEvent.Create("modify", OperationState.Done, 100, "Dry-run modify plan complete."));
            return OperationResult.Ok(
                "Dry-run completed without modifying Office.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["OperationId"] = opId,
                    ["PlannedConfigurationXml"] = targetXml,
                    ["PreviousConfigurationXml"] = previousXml,
                    ["DryRun"] = "true"
                });
        }

        progress?.Report(ProgressEvent.Create("modify", OperationState.Install, 65, "Applying Office delta via ODT..."));
        OperationResult odtResult = await _odt.RunConfigureAsync(
            targetModel,
            request.OdtSetupPath,
            request.ProxyUrl,
            cancellationToken).ConfigureAwait(false);

        if (!odtResult.Success)
        {
            _log.LogError($"[{opId}] ODT modify failed ({odtResult.Message}); initiating rollback to previous XML.");

            OperationContext? checkpoint = await _checkpoints.LoadAsync(opId, cancellationToken).ConfigureAwait(false);
            string rollbackXml = checkpoint?.PreviousConfigurationXml ?? previousXml;
            ConfigurationModel rollbackModel = OdtXmlSerializer.Deserialize(rollbackXml);

            OperationResult rollbackResult = await _odt.RunConfigureAsync(
                rollbackModel,
                request.OdtSetupPath,
                request.ProxyUrl,
                cancellationToken).ConfigureAwait(false);

            context.State = OperationState.Failed;
            context.LastError = rollbackResult.Success
                ? $"{odtResult.Message} (Rolled back to previous configuration.)"
                : $"{odtResult.Message} | Rollback also failed: {rollbackResult.Message}";
            await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);

            Dictionary<string, string> failDetails = new(StringComparer.Ordinal)
            {
                ["OperationId"] = opId,
                ["ModifyError"] = odtResult.Message,
                ["RollbackSucceeded"] = rollbackResult.Success.ToString(),
                ["RollbackError"] = rollbackResult.Success ? string.Empty : rollbackResult.Message
            };

            return OperationResult.Fail(ExitCode.OdtFailed, context.LastError, failDetails);
        }

        context.MarkStepCompleted(OperationState.Install);
        await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);

        if (targetChannel is not null)
        {
            OperationResult channelRes = await _channels.SetAsync(
                new ChannelRequest(targetChannel.OdtValue, TriggerUpdate: false, RequireElevation: request.RequireElevation),
                cancellationToken).ConfigureAwait(false);

            if (!channelRes.Success)
            {
                context.State = OperationState.Failed;
                context.LastError = channelRes.Message;
                await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);
                return channelRes;
            }
        }

        if (request.Optimize != OptimizationMode.None && _optimizer is not null)
        {
            progress?.Report(ProgressEvent.Create("modify", OperationState.Optimize, 85, $"Applying {request.Optimize} optimizations..."));
            OperationResult optResult = await _optimizer.ApplyAsync(request.Optimize, cancellationToken)
                .ConfigureAwait(false);
            if (!optResult.Success)
            {
                context.State = OperationState.Failed;
                context.LastError = optResult.Message;
                await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);
                return optResult;
            }

            context.MarkStepCompleted(OperationState.Optimize);
        }

        progress?.Report(ProgressEvent.Create("modify", OperationState.Verify, 95, "Verifying modified Office installation..."));
        ExistingOfficeInstall after = _detect.Detect();
        if (!after.IsInstalled)
        {
            return OperationResult.Fail(
                ExitCode.VerificationMismatch,
                "Post-modify verification failed: Office Click-to-Run installation is no longer detected.");
        }

        context.MarkStepCompleted(OperationState.Verify);
        context.MarkStepCompleted(OperationState.Done);
        await _checkpoints.SaveAsync(context, cancellationToken).ConfigureAwait(false);

        progress?.Report(ProgressEvent.Create("modify", OperationState.Done, 100, "Office modification completed."));
        return OperationResult.Ok(
            "Office installation modified successfully.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["OperationId"] = opId,
                ["Product"] = primaryProduct,
                ["Channel"] = targetChannelValue,
                ["ExcludedApps"] = string.Join(",", targetExcludes)
            });
    }

    /// <inheritdoc />
    public async Task<OperationResult> UninstallAsync(
        bool all = true,
        bool forceAppShutdown = true,
        bool requireElevation = true,
        string? odtSetupPath = null,
        string? proxyUrl = null,
        bool dryRun = false,
        IProgress<ProgressEvent>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!all)
        {
            return OperationResult.Fail(
                ExitCode.BadArgs,
                "Partial uninstall requires --remove via modify; use --all for full Click-to-Run removal.");
        }

        progress?.Report(ProgressEvent.Create("uninstall", OperationState.Detect, 10, "Detecting Click-to-Run installation..."));
        ExistingOfficeInstall existing = _detect.Detect();
        if (!existing.IsInstalled)
        {
            return OperationResult.Fail(ExitCode.OfficeNotInstalled, "No Click-to-Run Office installation detected.");
        }

        progress?.Report(ProgressEvent.Create("uninstall", OperationState.Preflight, 25, "Running uninstall pre-flight checks..."));
        OperationResult preflight = await _preflight.RunAsync(
            new PreflightRequest(
                RequireElevation: requireElevation && !dryRun,
                CheckNetwork: false,
                BlockIfOfficeRunning: !forceAppShutdown && !dryRun,
                ProxyUrl: proxyUrl),
            cancellationToken).ConfigureAwait(false);

        if (!preflight.Success)
        {
            return preflight;
        }

        ConfigurationModel removeModel = new()
        {
            RemoveAll = true,
            ForceAppShutdown = forceAppShutdown
        };

        string xml = OdtXmlSerializer.Serialize(removeModel);
        if (dryRun)
        {
            progress?.Report(ProgressEvent.Create("uninstall", OperationState.Done, 100, "Dry-run uninstall plan complete."));
            return OperationResult.Ok(
                "Dry-run uninstall completed.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["PlannedConfigurationXml"] = xml,
                    ["DryRun"] = "true"
                });
        }

        progress?.Report(ProgressEvent.Create("uninstall", OperationState.Install, 65, "Running ODT uninstall (<Remove All=\"TRUE\" />)..."));
        OperationResult result = await _odt.RunConfigureAsync(removeModel, odtSetupPath, proxyUrl, cancellationToken)
            .ConfigureAwait(false);

        if (!result.Success)
        {
            return result;
        }

        progress?.Report(ProgressEvent.Create("uninstall", OperationState.Done, 100, "Office uninstalled."));
        return OperationResult.Ok("Office Click-to-Run uninstalled successfully.");
    }

    private static ConfigurationModel BuildConfiguration(
        string product,
        string arch,
        string channel,
        IReadOnlyList<string> excludes)
    {
        return new ConfigurationModel
        {
            Product = product,
            Arch = arch,
            Channel = channel,
            ExcludeApps = [.. excludes]
        };
    }

    private static bool TryNormalizeApps(
        IReadOnlyList<string>? rawApps,
        out List<string> normalized,
        out string? error)
    {
        normalized = [];
        error = null;
        if (rawApps is null)
        {
            return true;
        }

        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in rawApps)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            if (!ExcludeAppIds.IsValid(raw))
            {
                error = $"Unsupported Office app ID '{raw}'.";
                return false;
            }

            string canonical = ExcludeAppIds.Normalize(raw);
            if (seen.Add(canonical))
            {
                normalized.Add(canonical);
            }
        }

        return true;
    }
}
