using System.CommandLine;
using Omi.Core.Models;

namespace Omi.Cli.Commands;

/// <summary>
/// Builds the <c>omi-cli telemetry apply|revert</c> command tree.
/// </summary>
public static class TelemetryCommand
{
    public static Command Create(GlobalOptions globals, OmiCliServices services, IReadOnlyList<string> rawArgs)
    {
        Option<string> scopeOpt = new("--scope")
        {
            Description = "Target scope: user, machine, or both.",
            DefaultValueFactory = _ => "both"
        };
        Option<bool> deleteTasksOpt = new("--delete-tasks")
        {
            Description = "Delete Office telemetry scheduled tasks instead of disabling them."
        };
        Option<bool> hostsBlockOpt = new("--hosts-block")
        {
            Description = "Manage delimited # OMI-BEGIN / # OMI-END telemetry entries in hosts."
        };
        Option<bool> reapplyOpt = new("--reapply")
        {
            Description = "Mark run as an idempotent re-application after Office updates."
        };

        Command applyCmd = new("apply", "Apply Office telemetry/privacy hardening.")
        {
            scopeOpt, deleteTasksOpt, hostsBlockOpt, reapplyOpt
        };

        applyCmd.SetAction(async (parseResult, ct) =>
        {
            if (!CommandHelpers.TryParseTelemetryScope(parseResult.GetValue(scopeOpt), out TelemetryScope scope))
            {
                return CommandHelpers.WriteResult(
                    parseResult,
                    globals,
                    OperationResult.Fail(ExitCode.BadArgs, "Invalid --scope value. Expected user, machine, or both."));
            }

            bool needsMachineElevation = scope is TelemetryScope.Machine or TelemetryScope.Both
                || parseResult.GetValue(hostsBlockOpt);
            if (needsMachineElevation)
            {
                int? elevationCode = CommandHelpers.CheckElevation(parseResult, globals, services, rawArgs);
                if (elevationCode.HasValue)
                {
                    return elevationCode.Value;
                }
            }

            if (parseResult.GetValue(globals.DryRun))
            {
                return CommandHelpers.WriteResult(
                    parseResult,
                    globals,
                    OperationResult.Ok($"Dry-run: would apply telemetry scope={scope}."));
            }

            using CancellationTokenSource timeoutCts = CommandHelpers.CreateTimeoutTokenSource(parseResult, globals, ct);
            TelemetryOptions opts = new(
                Scope: scope,
                DeleteTasks: parseResult.GetValue(deleteTasksOpt),
                HostsBlock: parseResult.GetValue(hostsBlockOpt),
                Reapply: parseResult.GetValue(reapplyOpt));

            OperationResult result = await services.Telemetry.ApplyAsync(opts, timeoutCts.Token)
                .ConfigureAwait(false);
            return CommandHelpers.WriteResult(parseResult, globals, result);
        });

        Option<string> revertScopeOpt = new("--scope")
        {
            Description = "Target scope: user, machine, or both.",
            DefaultValueFactory = _ => "both"
        };
        Option<bool> revertHostsOpt = new("--hosts-block")
        {
            Description = "Also remove # OMI-BEGIN / # OMI-END from hosts when scope is user."
        };

        Command revertCmd = new("revert", "Revert OMI telemetry/privacy hardening.")
        {
            revertScopeOpt, revertHostsOpt
        };

        revertCmd.SetAction(async (parseResult, ct) =>
        {
            if (!CommandHelpers.TryParseTelemetryScope(parseResult.GetValue(revertScopeOpt), out TelemetryScope scope))
            {
                return CommandHelpers.WriteResult(
                    parseResult,
                    globals,
                    OperationResult.Fail(ExitCode.BadArgs, "Invalid --scope value. Expected user, machine, or both."));
            }

            if (scope is TelemetryScope.Machine or TelemetryScope.Both || parseResult.GetValue(revertHostsOpt))
            {
                int? elevationCode = CommandHelpers.CheckElevation(parseResult, globals, services, rawArgs);
                if (elevationCode.HasValue)
                {
                    return elevationCode.Value;
                }
            }

            if (parseResult.GetValue(globals.DryRun))
            {
                return CommandHelpers.WriteResult(
                    parseResult,
                    globals,
                    OperationResult.Ok($"Dry-run: would revert telemetry scope={scope}."));
            }

            using CancellationTokenSource timeoutCts = CommandHelpers.CreateTimeoutTokenSource(parseResult, globals, ct);
            TelemetryOptions opts = new(
                Scope: scope,
                HostsBlock: parseResult.GetValue(revertHostsOpt));

            OperationResult result = await services.Telemetry.RevertAsync(opts, timeoutCts.Token)
                .ConfigureAwait(false);
            return CommandHelpers.WriteResult(parseResult, globals, result);
        });

        Command telemetryCmd = new("telemetry", "Apply or revert Office telemetry and privacy settings.")
        {
            applyCmd,
            revertCmd
        };

        return telemetryCmd;
    }
}
