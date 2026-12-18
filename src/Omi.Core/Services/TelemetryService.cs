using System.Collections.ObjectModel;
using System.Globalization;
using System.Security;
using System.Text;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.Native;

namespace Omi.Core.Services;

/// <summary>
/// Implements idempotent Office 16.0 telemetry/privacy patching and revert per <c>plan.md §5.5</c> and <c>§9</c>.
/// </summary>
public sealed class TelemetryService : ITelemetryService
{
    /// <summary>Begin marker for OMI-managed entries in the Windows <c>hosts</c> file.</summary>
    public const string HostsBeginMarker = "# OMI-BEGIN";

    /// <summary>Optional monthly scheduled task name per <c>prompt.md §2 M9</c>.</summary>
    public const string ReapplyTaskName = "OMI Reapply Telemetry";

    /// <summary>End marker for OMI-managed entries in the Windows <c>hosts</c> file.</summary>
    public const string HostsEndMarker = "# OMI-END";

    /// <summary>HKCU Telemetry registry path.</summary>
    public const string HkcuTelemetryKey = @"HKCU\Software\Microsoft\Office\16.0\Common\Telemetry";

    /// <summary>HKCU Feedback registry path.</summary>
    public const string HkcuFeedbackKey = @"HKCU\Software\Microsoft\Office\16.0\Common\Feedback";

    /// <summary>HKCU General registry path.</summary>
    public const string HkcuGeneralKey = @"HKCU\Software\Microsoft\Office\16.0\Common\General";

    /// <summary>HKCU Privacy registry path.</summary>
    public const string HkcuPrivacyKey = @"HKCU\Software\Microsoft\Office\16.0\Common\Privacy";

    /// <summary>HKLM Policy Privacy registry path.</summary>
    public const string HklmPolicyPrivacyKey = @"HKLM\Software\Policies\Microsoft\Office\16.0\Common\Privacy";

    /// <summary>HKLM Policy Internet registry path.</summary>
    public const string HklmPolicyInternetKey = @"HKLM\Software\Policies\Microsoft\Office\16.0\Common\Internet";

    private sealed record RegistryDwordPatch(string KeyPath, string ValueName, int Value);

    private static readonly IReadOnlyList<RegistryDwordPatch> UserPatches =
    [
        new(HkcuTelemetryKey, "EnableTelemetry", 0),
        new(HkcuTelemetryKey, "DisableTelemetry", 1),
        new(HkcuFeedbackKey, "Enabled", 0),
        new(HkcuFeedbackKey, "IncludeEmail", 0),
        new(HkcuGeneralKey, "ShownFirstRunOptin", 1),
        new(HkcuPrivacyKey, "DisconnectedState", 2),
        new(HkcuPrivacyKey, "UserContentDisabled", 1),
        new(HkcuPrivacyKey, "DownloadContentDisabled", 1),
        new(HkcuPrivacyKey, "ConnectedExperiencesDisabled", 1)
    ];

    private static readonly IReadOnlyList<RegistryDwordPatch> MachinePolicyPatches =
    [
        new(HklmPolicyPrivacyKey, "DisableTelemetry", 1),
        new(HklmPolicyPrivacyKey, "DisableAriaTelemetry", 1),
        new(HklmPolicyPrivacyKey, "DisableCustomerExperienceImprovementProgram", 1),
        new(HklmPolicyPrivacyKey, "DisableConnectedExperience", 1),
        new(HklmPolicyInternetKey, "UseOnlineContent", 0)
    ];

    /// <summary>
    /// All 8 Office telemetry and inventory scheduled tasks defined in <c>plan.md §5.5</c>.
    /// </summary>
    public static IReadOnlyList<string> ScheduledTaskNames { get; } = new ReadOnlyCollection<string>(
        [
            @"\Microsoft\Office\OfficeTelemetryAgentFallBack",
            @"\Microsoft\Office\OfficeTelemetryAgentFallBack2016",
            @"\Microsoft\Office\OfficeTelemetryAgentLogOn",
            @"\Microsoft\Office\OfficeTelemetryAgentLogOn2016",
            @"\Microsoft\Office\OfficeInventoryAgentFallBack",
            @"\Microsoft\Office\OfficeInventoryAgentFallBack2016",
            @"\Microsoft\Office\OfficeInventoryAgentLogOn",
            @"\Microsoft\Office\OfficeInventoryAgentLogOn2016"
        ]);

    /// <summary>
    /// Telemetry endpoints blocked when aggressive hosts mode is opted into.
    /// </summary>
    public static IReadOnlyList<string> TelemetryHosts { get; } = new ReadOnlyCollection<string>(
        [
            "telemetry.urs.microsoft.com",
            "vortex.data.microsoft.com",
            "vortex-win.data.microsoft.com",
            "nexus.officeapps.live.com",
            "nexusrules.officeapps.live.com",
            "browser.events.data.microsoft.com",
            "mobile.events.data.microsoft.com",
            "self.events.data.microsoft.com"
        ]);

    private readonly IRegistryWriter _registryWriter;
    private readonly ISchtasksRunner _schtasks;
    private readonly IHostsFileStore _hosts;
    private readonly ILogService _log;

    /// <summary>
    /// Initializes a new <see cref="TelemetryService"/>.
    /// </summary>
    public TelemetryService(
        IRegistryWriter registryWriter,
        ISchtasksRunner schtasks,
        IHostsFileStore hosts,
        ILogService log)
    {
        ArgumentNullException.ThrowIfNull(registryWriter);
        ArgumentNullException.ThrowIfNull(schtasks);
        ArgumentNullException.ThrowIfNull(hosts);
        ArgumentNullException.ThrowIfNull(log);

        _registryWriter = registryWriter;
        _schtasks = schtasks;
        _hosts = hosts;
        _log = log;
    }

    /// <inheritdoc />
    public Task<OperationResult> ApplyAsync(OptimizationMode mode, CancellationToken cancellationToken = default)
    {
        return mode switch
        {
            OptimizationMode.None => Task.FromResult(OperationResult.Ok("Telemetry optimization skipped.")),
            OptimizationMode.Standard => ApplyAsync(
                new TelemetryOptions(
                    Scope: TelemetryScope.User,
                    DeleteTasks: false,
                    HostsBlock: false,
                    ManageScheduledTasks: true),
                cancellationToken),
            OptimizationMode.Aggressive => ApplyAsync(
                new TelemetryOptions(
                    Scope: TelemetryScope.Both,
                    DeleteTasks: false,
                    HostsBlock: true,
                    ManageScheduledTasks: true),
                cancellationToken),
            _ => Task.FromResult(OperationResult.Fail(ExitCode.BadArgs, $"Unsupported optimization mode '{mode}'."))
        };
    }

    /// <inheritdoc />
    public async Task<OperationResult> ApplyAsync(
        TelemetryOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];
        int registryWrites = 0;
        int tasksUpdated = 0;
        bool hostsUpdated = false;

        bool applyUser = options.Scope is TelemetryScope.User or TelemetryScope.Both;
        bool applyMachine = options.Scope is TelemetryScope.Machine or TelemetryScope.Both;
        bool manageTasks = options.ManageScheduledTasks ?? applyMachine;

        if (applyUser)
        {
            registryWrites += ApplyRegistryPatches(UserPatches, failures);
        }

        if (applyMachine)
        {
            registryWrites += ApplyRegistryPatches(MachinePolicyPatches, failures);
        }

        if (manageTasks)
        {
            tasksUpdated += await ApplyScheduledTasksAsync(options.DeleteTasks, failures, cancellationToken)
                .ConfigureAwait(false);
        }

        if (options.HostsBlock)
        {
            hostsUpdated = await ApplyHostsBlockAsync(failures, cancellationToken).ConfigureAwait(false);
        }

        Dictionary<string, string> details = new(StringComparer.Ordinal)
        {
            ["Scope"] = options.Scope.ToString(),
            ["Reapply"] = options.Reapply.ToString(),
            ["RegistryWrites"] = registryWrites.ToString(CultureInfo.InvariantCulture),
            ["TasksUpdated"] = tasksUpdated.ToString(CultureInfo.InvariantCulture),
            ["HostsUpdated"] = hostsUpdated.ToString(),
            ["FailureCount"] = failures.Count.ToString(CultureInfo.InvariantCulture)
        };

        if (failures.Count == 0)
        {
            string msg = options.Reapply
                ? "Re-applied Office telemetry/privacy configuration."
                : "Applied Office telemetry/privacy configuration.";
            _log.LogInfo($"{msg} (Registry={registryWrites}, Tasks={tasksUpdated}, Hosts={hostsUpdated}).");
            return OperationResult.Ok(msg, details);
        }

        string partialMsg = $"Telemetry patch partially applied with {failures.Count} error(s): {string.Join(" | ", failures)}";
        _log.LogError(partialMsg);
        return OperationResult.Fail(ExitCode.TelemetryPartial, partialMsg, details);
    }

    /// <inheritdoc />
    public async Task<OperationResult> RevertAsync(
        TelemetryOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];
        int registryUpdates = 0;
        int tasksRestored = 0;
        bool hostsRemoved = false;

        bool revertUser = options.Scope is TelemetryScope.User or TelemetryScope.Both;
        bool revertMachine = options.Scope is TelemetryScope.Machine or TelemetryScope.Both;
        bool manageTasks = options.ManageScheduledTasks ?? revertMachine;

        if (revertUser)
        {
            foreach (RegistryDwordPatch patch in UserPatches)
            {
                try
                {
                    _registryWriter.DeleteValue(patch.KeyPath, patch.ValueName);
                    registryUpdates++;
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
                {
                    failures.Add($"{patch.KeyPath}\\{patch.ValueName}: {ex.Message}");
                }
            }
        }

        if (revertMachine)
        {
            // Per plan.md §9: HKLM policy values are set to 0, not deleted.
            foreach (RegistryDwordPatch patch in MachinePolicyPatches)
            {
                try
                {
                    _registryWriter.SetDword(patch.KeyPath, patch.ValueName, 0);
                    registryUpdates++;
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
                {
                    failures.Add($"{patch.KeyPath}\\{patch.ValueName}: {ex.Message}");
                }
            }
        }

        if (manageTasks)
        {
            tasksRestored += await RevertScheduledTasksAsync(failures, cancellationToken).ConfigureAwait(false);
        }

        if (options.HostsBlock || revertMachine)
        {
            hostsRemoved = await RemoveHostsBlockAsync(failures, cancellationToken).ConfigureAwait(false);
        }

        Dictionary<string, string> details = new(StringComparer.Ordinal)
        {
            ["Scope"] = options.Scope.ToString(),
            ["RegistryUpdates"] = registryUpdates.ToString(CultureInfo.InvariantCulture),
            ["TasksRestored"] = tasksRestored.ToString(CultureInfo.InvariantCulture),
            ["HostsBlockRemoved"] = hostsRemoved.ToString(),
            ["FailureCount"] = failures.Count.ToString(CultureInfo.InvariantCulture)
        };

        if (failures.Count == 0)
        {
            const string msg = "Reverted Office telemetry/privacy configuration.";
            _log.LogInfo(msg);
            return OperationResult.Ok(msg, details);
        }

        string partialMsg = $"Telemetry revert completed with {failures.Count} error(s): {string.Join(" | ", failures)}";
        _log.LogError(partialMsg);
        return OperationResult.Fail(ExitCode.TelemetryPartial, partialMsg, details);
    }

    /// <inheritdoc />
    public Task<bool> IsReapplyTaskScheduledAsync(CancellationToken cancellationToken = default)
    {
        return _schtasks.TaskExistsAsync(ReapplyTaskName, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<OperationResult> ConfigureReapplyTaskAsync(
        bool enable,
        string? cliExecutablePath = null,
        CancellationToken cancellationToken = default)
    {
        if (!enable)
        {
            if (!await _schtasks.TaskExistsAsync(ReapplyTaskName, cancellationToken).ConfigureAwait(false))
            {
                return OperationResult.Ok($"Scheduled task '{ReapplyTaskName}' is not present.");
            }

            ProcessRunResult delRes = await _schtasks.DeleteTaskAsync(ReapplyTaskName, cancellationToken)
                .ConfigureAwait(false);
            if (delRes.ExitCode != 0)
            {
                string err = string.IsNullOrWhiteSpace(delRes.StandardError) ? delRes.StandardOutput : delRes.StandardError;
                return OperationResult.Fail(
                    ExitCode.TelemetryPartial,
                    $"Failed to remove scheduled task '{ReapplyTaskName}': {err}".Trim());
            }

            _log.LogInfo($"Removed scheduled task '{ReapplyTaskName}'.");
            return OperationResult.Ok($"Removed scheduled task '{ReapplyTaskName}'.");
        }

        string cliPath = string.IsNullOrWhiteSpace(cliExecutablePath)
            ? Path.Combine(AppContext.BaseDirectory, "omi-cli.exe")
            : Path.GetFullPath(cliExecutablePath.Trim());

        string command = $"\"{cliPath}\" telemetry apply --reapply --scope both --no-elevate";
        ProcessRunResult createRes = await _schtasks.CreateMonthlyTaskAsync(ReapplyTaskName, command, cancellationToken)
            .ConfigureAwait(false);

        if (createRes.ExitCode != 0)
        {
            string err = string.IsNullOrWhiteSpace(createRes.StandardError) ? createRes.StandardOutput : createRes.StandardError;
            return OperationResult.Fail(
                ExitCode.TelemetryPartial,
                $"Failed to register scheduled task '{ReapplyTaskName}': {err}".Trim());
        }

        _log.LogInfo($"Registered monthly scheduled task '{ReapplyTaskName}' -> {command}.");
        return OperationResult.Ok(
            $"Scheduled monthly task '{ReapplyTaskName}'.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["TaskName"] = ReapplyTaskName,
                ["Command"] = command
            });
    }

    /// <summary>
    /// Inspects all 14 <c>plan.md §5.5</c> HKCU and HKLM registry values against expected hardened state.
    /// </summary>
    internal static (int HardenedCount, int TotalCount, IReadOnlyList<string> DriftedEntries) InspectRegistryDrift(
        IRegistryReader reader)
    {
        List<string> drifted = [];
        int hardened = 0;
        int total = UserPatches.Count + MachinePolicyPatches.Count;

        foreach (RegistryDwordPatch patch in UserPatches.Concat(MachinePolicyPatches))
        {
            int? current = reader.GetDword(patch.KeyPath, patch.ValueName);
            if (current == patch.Value)
            {
                hardened++;
            }
            else
            {
                drifted.Add($"{patch.KeyPath}\\{patch.ValueName} (expected {patch.Value}, got {current?.ToString(CultureInfo.InvariantCulture) ?? "unset"})");
            }
        }

        return (hardened, total, drifted);
    }

    private int ApplyRegistryPatches(IReadOnlyList<RegistryDwordPatch> patches, List<string> failures)
    {
        int count = 0;
        foreach (RegistryDwordPatch patch in patches)
        {
            try
            {
                _registryWriter.SetDword(patch.KeyPath, patch.ValueName, patch.Value);
                count++;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
            {
                failures.Add($"{patch.KeyPath}\\{patch.ValueName}: {ex.Message}");
            }
        }

        return count;
    }

    private async Task<int> ApplyScheduledTasksAsync(
        bool deleteTasks,
        List<string> failures,
        CancellationToken cancellationToken)
    {
        int updated = 0;
        foreach (string taskName in ScheduledTaskNames)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!await _schtasks.TaskExistsAsync(taskName, cancellationToken).ConfigureAwait(false))
            {
                continue;
            }

            ProcessRunResult res = deleteTasks
                ? await _schtasks.DeleteTaskAsync(taskName, cancellationToken).ConfigureAwait(false)
                : await _schtasks.ChangeTaskStateAsync(taskName, enable: false, cancellationToken).ConfigureAwait(false);

            if (res.ExitCode == 0)
            {
                updated++;
            }
            else
            {
                string detail = string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError;
                failures.Add($"Task '{taskName}': exit {res.ExitCode} {detail}".Trim());
            }
        }

        return updated;
    }

    private async Task<int> RevertScheduledTasksAsync(
        List<string> failures,
        CancellationToken cancellationToken)
    {
        int restored = 0;
        foreach (string taskName in ScheduledTaskNames)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!await _schtasks.TaskExistsAsync(taskName, cancellationToken).ConfigureAwait(false))
            {
                continue;
            }

            ProcessRunResult res = await _schtasks.ChangeTaskStateAsync(taskName, enable: true, cancellationToken)
                .ConfigureAwait(false);

            if (res.ExitCode == 0)
            {
                restored++;
            }
            else
            {
                string detail = string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError;
                failures.Add($"Task '{taskName}': exit {res.ExitCode} {detail}".Trim());
            }
        }

        return restored;
    }

    private async Task<bool> ApplyHostsBlockAsync(List<string> failures, CancellationToken cancellationToken)
    {
        try
        {
            string existing = await _hosts.ReadAsync(cancellationToken).ConfigureAwait(false);
            string stripped = StripOmiBlock(existing);

            StringBuilder sb = new();
            if (!string.IsNullOrEmpty(stripped))
            {
                sb.Append(stripped.TrimEnd());
                sb.Append("\r\n\r\n");
            }

            sb.Append(HostsBeginMarker).Append("\r\n");
            foreach (string host in TelemetryHosts)
            {
                sb.Append("0.0.0.0 ").Append(host).Append("\r\n");
            }

            sb.Append(HostsEndMarker).Append("\r\n");

            await _hosts.WriteAtomicAsync(sb.ToString(), cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            failures.Add($"hosts: {ex.Message}");
            return false;
        }
    }

    private async Task<bool> RemoveHostsBlockAsync(List<string> failures, CancellationToken cancellationToken)
    {
        try
        {
            string existing = await _hosts.ReadAsync(cancellationToken).ConfigureAwait(false);
            if (!existing.Contains(HostsBeginMarker, StringComparison.Ordinal))
            {
                return false;
            }

            string stripped = StripOmiBlock(existing);
            string finalContent = string.IsNullOrWhiteSpace(stripped) ? string.Empty : stripped.TrimEnd() + "\r\n";
            await _hosts.WriteAtomicAsync(finalContent, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            failures.Add($"hosts: {ex.Message}");
            return false;
        }
    }

    private static string StripOmiBlock(string content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return string.Empty;
        }

        string[] lines = content.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        List<string> kept = [];
        bool inBlock = false;

        foreach (string line in lines)
        {
            string trimmed = line.Trim();
            if (string.Equals(trimmed, HostsBeginMarker, StringComparison.Ordinal))
            {
                inBlock = true;
                continue;
            }

            if (string.Equals(trimmed, HostsEndMarker, StringComparison.Ordinal))
            {
                inBlock = false;
                continue;
            }

            if (!inBlock)
            {
                kept.Add(line);
            }
        }

        return string.Join("\r\n", kept).TrimEnd();
    }
}
