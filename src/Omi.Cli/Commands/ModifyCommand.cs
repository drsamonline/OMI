using System.CommandLine;
using Omi.Core.Models;
using Omi.Core.StateMachine;

namespace Omi.Cli.Commands;

/// <summary>
/// Builds the <c>omi-cli modify</c> command.
/// </summary>
public static class ModifyCommand
{
    public static Command Create(GlobalOptions globals, OmiCliServices services, IReadOnlyList<string> rawArgs)
    {
        Option<string[]> addOpt = new("--add") { Description = "App ID(s) to add to the existing Office install." };
        Option<string[]> removeOpt = new("--remove") { Description = "App ID(s) to remove from the existing Office install." };
        Option<string?> channelOpt = new("--channel") { Description = "Optional target update channel." };
        Option<string?> optimizeOpt = new("--optimize")
        {
            Description = "Post-modify telemetry strip: none, standard, or aggressive.",
            DefaultValueFactory = _ => "none"
        };
        Option<string?> odtOpt = new("--odt") { Description = "Explicit path to ODT setup.exe." };

        Command cmd = new("modify", "Add/remove apps or switch channels on an existing install in place.")
        {
            addOpt, removeOpt, channelOpt, optimizeOpt, odtOpt
        };

        cmd.SetAction(async (parseResult, ct) =>
        {
            if (!CommandHelpers.TryParseOptimizationMode(parseResult.GetValue(optimizeOpt), out OptimizationMode mode))
            {
                return CommandHelpers.WriteResult(
                    parseResult,
                    globals,
                    OperationResult.Fail(ExitCode.BadArgs, "Invalid --optimize value. Expected none, standard, or aggressive."));
            }

            int? elevationCode = CommandHelpers.CheckElevation(parseResult, globals, services, rawArgs);
            if (elevationCode.HasValue)
            {
                return elevationCode.Value;
            }

            using CancellationTokenSource timeoutCts = CommandHelpers.CreateTimeoutTokenSource(parseResult, globals, ct);
            IProgress<ProgressEvent> progress = CommandHelpers.CreateProgressReporter(parseResult, globals, streamNdjson: false);

            ModifyRequest request = new(
                AddApps: CommandHelpers.SplitCsv(parseResult.GetValue(addOpt)),
                RemoveApps: CommandHelpers.SplitCsv(parseResult.GetValue(removeOpt)),
                Channel: parseResult.GetValue(channelOpt),
                Optimize: mode,
                OdtSetupPath: parseResult.GetValue(odtOpt),
                ProxyUrl: parseResult.GetValue(globals.Proxy),
                RequireElevation: !parseResult.GetValue(globals.NoElevate),
                DryRun: parseResult.GetValue(globals.DryRun));

            OperationResult result = await services.Modify.ModifyAsync(request, progress, timeoutCts.Token)
                .ConfigureAwait(false);
            return CommandHelpers.WriteResult(parseResult, globals, result);
        });

        return cmd;
    }
}
