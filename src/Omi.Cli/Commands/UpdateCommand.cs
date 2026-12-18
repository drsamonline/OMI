using System.CommandLine;
using Omi.Core.Models;
using Omi.Core.Services;

namespace Omi.Cli.Commands;

/// <summary>
/// Builds the <c>omi-cli update</c> command for updating an already-installed Click-to-Run Office build.
/// </summary>
public static class UpdateCommand
{
    public static Command Create(GlobalOptions globals, OmiCliServices services, IReadOnlyList<string> rawArgs)
    {
        Option<string?> targetVersionOpt = new("--target-version") { Description = "Optional target build version (e.g. 16.0.17928.20156)." };
        Option<bool> silentOpt = new("--silent") { Description = "Suppress the Click-to-Run updater UI (displaylevel=false)." };
        Option<bool> forceShutdownOpt = new("--force-shutdown") { Description = "Close running Office apps during update (forceappshutdown=true)." };
        Option<bool> reapplyTelemetryOpt = new("--reapply-telemetry") { Description = "Re-apply standard telemetry hardening after updating." };

        Command cmd = new("update", "Update the currently installed Click-to-Run Office build in place.")
        {
            targetVersionOpt, silentOpt, forceShutdownOpt, reapplyTelemetryOpt
        };

        cmd.SetAction(async (parseResult, ct) =>
        {
            int? elevationCode = CommandHelpers.CheckElevation(parseResult, globals, services, rawArgs);
            if (elevationCode.HasValue)
            {
                return elevationCode.Value;
            }

            using CancellationTokenSource timeoutCts = CommandHelpers.CreateTimeoutTokenSource(parseResult, globals, ct);
            UpdateRequest request = new(
                TargetVersion: parseResult.GetValue(targetVersionOpt),
                Silent: parseResult.GetValue(silentOpt),
                ForceShutdown: parseResult.GetValue(forceShutdownOpt),
                DryRun: parseResult.GetValue(globals.DryRun),
                RequireElevation: !parseResult.GetValue(globals.NoElevate));

            OperationResult result = await services.Channel.UpdateAsync(request, timeoutCts.Token).ConfigureAwait(false);
            if (result.Success && !request.DryRun && parseResult.GetValue(reapplyTelemetryOpt))
            {
                OperationResult telemetryRes = await services.Telemetry.ApplyAsync(
                    new TelemetryOptions(TelemetryScope.Both, DeleteTasks: false, HostsBlock: false, Reapply: true),
                    timeoutCts.Token).ConfigureAwait(false);

                Dictionary<string, string> merged = result.Details is null
                    ? new(StringComparer.Ordinal)
                    : new(result.Details, StringComparer.Ordinal);
                merged["TelemetryReapplied"] = telemetryRes.Success.ToString();
                if (!telemetryRes.Success)
                {
                    return CommandHelpers.WriteResult(parseResult, globals, telemetryRes);
                }

                result = OperationResult.Ok($"{result.Message} Telemetry hardening reapplied.", merged);
            }

            return CommandHelpers.WriteResult(parseResult, globals, result);
        });

        return cmd;
    }
}
