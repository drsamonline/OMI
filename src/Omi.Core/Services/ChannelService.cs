using Omi.Core.Configuration;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.Native;

namespace Omi.Core.Services;

/// <summary>
/// Implements two-step Click-to-Run channel inspection and switching per <c>plan.md §5.6</c>.
/// </summary>
public sealed class ChannelService : IChannelService
{
    private const string UpdateChannelValueName = "UpdateChannel";
    private const string UpdateChannelIdValueName = "UpdateChannelId";
    private const string ClientExecutableName = "OfficeC2RClient.exe";

    private readonly IRegistryReader _registryReader;
    private readonly IRegistryWriter _registryWriter;
    private readonly IEnvironmentProbe _environment;
    private readonly IProcessRunner _processRunner;
    private readonly IDetectService _detect;
    private readonly ILogService _log;

    /// <summary>
    /// Initializes a new <see cref="ChannelService"/>.
    /// </summary>
    public ChannelService(
        IRegistryReader registryReader,
        IRegistryWriter registryWriter,
        IEnvironmentProbe environment,
        IProcessRunner processRunner,
        IDetectService detect,
        ILogService log)
    {
        ArgumentNullException.ThrowIfNull(registryReader);
        ArgumentNullException.ThrowIfNull(registryWriter);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(processRunner);
        ArgumentNullException.ThrowIfNull(detect);
        ArgumentNullException.ThrowIfNull(log);

        _registryReader = registryReader;
        _registryWriter = registryWriter;
        _environment = environment;
        _processRunner = processRunner;
        _detect = detect;
        _log = log;
    }

    /// <inheritdoc />
    public OperationResult GetCurrentChannel()
    {
        ExistingOfficeInstall existing = _detect.Detect();
        if (!existing.IsInstalled)
        {
            return OperationResult.Fail(ExitCode.OfficeNotInstalled, "No Click-to-Run Office installation detected.");
        }

        string? rawChannel = _registryReader.GetString(PreflightService.ClickToRunConfigKey, UpdateChannelValueName);
        string? rawId = _registryReader.GetString(PreflightService.ClickToRunConfigKey, UpdateChannelIdValueName);
        ChannelInfo? known = ProductCatalog.FindChannel(rawId) ?? ProductCatalog.FindChannel(rawChannel);

        Dictionary<string, string> details = new(StringComparer.Ordinal)
        {
            ["UpdateChannel"] = rawChannel ?? existing.Channel ?? string.Empty,
            ["UpdateChannelId"] = rawId ?? existing.UpdateChannelId ?? string.Empty,
            ["ResolvedChannel"] = known?.OdtValue ?? rawChannel ?? string.Empty,
            ["DisplayName"] = known?.DisplayName ?? rawChannel ?? "Unknown"
        };

        return OperationResult.Ok($"Current Office channel: {details["DisplayName"]}.", details);
    }

    /// <inheritdoc />
    public async Task<OperationResult> SetAsync(
        ChannelRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ChannelInfo? target = ProductCatalog.FindChannel(request.Channel);
        if (target is null)
        {
            return OperationResult.Fail(ExitCode.BadArgs, $"Unknown Office update channel '{request.Channel}'.");
        }

        ExistingOfficeInstall existing = _detect.Detect();
        if (!existing.IsInstalled)
        {
            return OperationResult.Fail(ExitCode.OfficeNotInstalled, "No Click-to-Run Office installation detected.");
        }

        if (request.DryRun)
        {
            return OperationResult.Ok(
                $"Dry-run: would switch Office update channel to {target.DisplayName}.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["UpdateChannel"] = target.OdtValue,
                    ["UpdateChannelId"] = target.UpdateChannelId,
                    ["DisplayName"] = target.DisplayName,
                    ["DryRun"] = "true"
                });
        }

        if (request.RequireElevation && !_environment.IsElevated())
        {
            return OperationResult.Fail(
                ExitCode.ElevationRequired,
                "Administrator elevation is required to change the Office update channel.");
        }

        _log.LogInfo($"Switching Office channel to '{target.OdtValue}' ({target.UpdateChannelId}).");

        _registryWriter.SetString(PreflightService.ClickToRunConfigKey, UpdateChannelValueName, target.OdtValue);
        _registryWriter.SetString(PreflightService.ClickToRunConfigKey, UpdateChannelIdValueName, target.UpdateChannelId);

        string triggerMode = "skipped";
        if (request.TriggerUpdate)
        {
            string? c2rPath = ResolveOfficeC2RClientPath(
                request.ClientFolderOverride ?? existing.ClientFolder,
                allowCommonFilesFallback: request.ClientFolderOverride is null);
            if (c2rPath is not null)
            {
                ProcessRunResult updateResult = await _processRunner.RunAsync(
                    c2rPath,
                    ["/update", "user"],
                    workingDirectory: Path.GetDirectoryName(c2rPath),
                    cancellationToken).ConfigureAwait(false);

                if (updateResult.ExitCode == 0)
                {
                    triggerMode = "update";
                }
                else
                {
                    _log.LogWarn(
                        $"OfficeC2RClient /update user exited with {updateResult.ExitCode}; falling back to /changesetting.");

                    ProcessRunResult fallbackResult = await _processRunner.RunAsync(
                        c2rPath,
                        ["/changesetting", $"Channel={target.OdtValue}"],
                        workingDirectory: Path.GetDirectoryName(c2rPath),
                        cancellationToken).ConfigureAwait(false);

                    if (fallbackResult.ExitCode != 0)
                    {
                        _log.LogWarn($"OfficeC2RClient /changesetting exited with {fallbackResult.ExitCode}.");
                        triggerMode = "failed";
                    }
                    else
                    {
                        triggerMode = "changesetting";
                    }
                }
            }
            else
            {
                _log.LogWarn("OfficeC2RClient.exe was not found; registry channel values updated without triggering update.");
                triggerMode = "client-missing";
            }
        }

        // Verify by re-reading both registry values.
        string? verifyChannel = _registryReader.GetString(PreflightService.ClickToRunConfigKey, UpdateChannelValueName);
        string? verifyId = _registryReader.GetString(PreflightService.ClickToRunConfigKey, UpdateChannelIdValueName);

        bool channelMatches = string.Equals(verifyChannel, target.OdtValue, StringComparison.OrdinalIgnoreCase);
        bool idMatches = string.Equals(verifyId, target.UpdateChannelId, StringComparison.OrdinalIgnoreCase);

        Dictionary<string, string> details = new(StringComparer.Ordinal)
        {
            ["UpdateChannel"] = verifyChannel ?? string.Empty,
            ["UpdateChannelId"] = verifyId ?? string.Empty,
            ["DisplayName"] = target.DisplayName,
            ["TriggerMode"] = triggerMode
        };

        if (!channelMatches || !idMatches)
        {
            const string mismatch = "Post-update registry verification mismatch after setting update channel.";
            _log.LogError($"{mismatch} Expected '{target.OdtValue}' ({target.UpdateChannelId}), got '{verifyChannel}' ({verifyId}).");
            return OperationResult.Fail(ExitCode.VerificationMismatch, mismatch, details);
        }

        _log.LogInfo($"Verified channel switch to '{target.OdtValue}' ({target.UpdateChannelId}).");
        return OperationResult.Ok($"Switched Office update channel to {target.DisplayName}.", details);
    }

    /// <inheritdoc />
    public async Task<OperationResult> UpdateAsync(
        UpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        string? targetVersion = null;
        if (!string.IsNullOrWhiteSpace(request.TargetVersion))
        {
            targetVersion = request.TargetVersion.Trim();
            if (!Version.TryParse(targetVersion, out _))
            {
                return OperationResult.Fail(
                    ExitCode.BadArgs,
                    $"Invalid target version '{request.TargetVersion}'. Expected a build number such as 16.0.17928.20156.");
            }
        }

        ExistingOfficeInstall existing = _detect.Detect();
        if (!existing.IsInstalled)
        {
            return OperationResult.Fail(ExitCode.OfficeNotInstalled, "No Click-to-Run Office installation detected.");
        }

        string? c2rPath = ResolveOfficeC2RClientPath(
            request.ClientFolderOverride ?? existing.ClientFolder,
            allowCommonFilesFallback: request.ClientFolderOverride is null);
        List<string> args = ["/update", "user"];
        if (request.Silent)
        {
            args.Add("displaylevel=false");
        }

        if (request.ForceShutdown)
        {
            args.Add("forceappshutdown=true");
        }

        if (targetVersion is not null)
        {
            args.Add($"updatetoversion={targetVersion}");
        }

        string commandPreview = $"{c2rPath ?? ClientExecutableName} {string.Join(' ', args)}";
        Dictionary<string, string> details = new(StringComparer.Ordinal)
        {
            ["PreviousVersion"] = existing.Version ?? string.Empty,
            ["Channel"] = existing.Channel ?? string.Empty,
            ["TargetVersion"] = targetVersion ?? "Latest",
            ["CommandLine"] = commandPreview
        };

        if (request.DryRun)
        {
            details["DryRun"] = "true";
            return OperationResult.Ok("Dry-run completed without triggering an Office update.", details);
        }

        if (request.RequireElevation && !_environment.IsElevated())
        {
            return OperationResult.Fail(
                ExitCode.ElevationRequired,
                "Administrator elevation is required to update the installed Office build.");
        }

        if (c2rPath is null)
        {
            return OperationResult.Fail(
                ExitCode.PreflightFailed,
                "OfficeC2RClient.exe was not found in the Click-to-Run installation folder.",
                details);
        }

        _log.LogInfo($"Triggering Click-to-Run update: {commandPreview}");
        ProcessRunResult updateResult = await _processRunner.RunAsync(
            c2rPath,
            args,
            workingDirectory: Path.GetDirectoryName(c2rPath),
            cancellationToken).ConfigureAwait(false);

        details["ClientExitCode"] = updateResult.ExitCode.ToString(System.Globalization.CultureInfo.InvariantCulture);

        if (updateResult.ExitCode != 0)
        {
            _log.LogError($"OfficeC2RClient /update exited with code {updateResult.ExitCode}.");
            return OperationResult.Fail(
                ExitCode.OdtFailed,
                $"Office Click-to-Run updater exited with code {updateResult.ExitCode}.",
                details);
        }

        ExistingOfficeInstall after = _detect.Detect();
        details["CurrentVersion"] = after.Version ?? existing.Version ?? string.Empty;
        details["TriggerMode"] = "update";

        string summary = string.Equals(details["PreviousVersion"], details["CurrentVersion"], StringComparison.Ordinal)
            ? $"Office update check completed on {existing.Channel ?? "current"} channel ({details["CurrentVersion"]})."
            : $"Office updated from {details["PreviousVersion"]} to {details["CurrentVersion"]}.";
        _log.LogInfo(summary);
        return OperationResult.Ok(summary, details);
    }

    private static string? ResolveOfficeC2RClientPath(string? clientFolder, bool allowCommonFilesFallback)
    {
        if (!string.IsNullOrWhiteSpace(clientFolder))
        {
            string candidate = Path.Combine(clientFolder.Trim(), ClientExecutableName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        if (!allowCommonFilesFallback)
        {
            return null;
        }

        string commonFiles = Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles);
        if (!string.IsNullOrWhiteSpace(commonFiles))
        {
            string fallback = Path.Combine(commonFiles, "Microsoft Shared", "ClickToRun", ClientExecutableName);
            if (File.Exists(fallback))
            {
                return fallback;
            }
        }

        return null;
    }
}
