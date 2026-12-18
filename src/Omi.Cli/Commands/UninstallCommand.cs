using System.CommandLine;
using Omi.Core.Models;
using Omi.Core.StateMachine;

namespace Omi.Cli.Commands;

/// <summary>
/// Builds the <c>omi-cli uninstall [--all] [--clean-leftovers]</c> command.
/// </summary>
public static class UninstallCommand
{
    public static Command Create(GlobalOptions globals, OmiCliServices services, IReadOnlyList<string> rawArgs)
    {
        Option<bool> allOpt = new("--all")
        {
            Description = "Remove all Click-to-Run Office products via ODT <Remove All=\"TRUE\" />.",
            DefaultValueFactory = _ => true
        };
        Option<bool> cleanLeftoversOpt = new("--clean-leftovers")
        {
            Description = "Clean ODT/OMI temporary working directories after uninstall succeeds."
        };
        Option<string?> odtOpt = new("--odt") { Description = "Explicit path to ODT setup.exe." };

        Command cmd = new("uninstall", "Uninstall Click-to-Run Office via ODT.")
        {
            allOpt, cleanLeftoversOpt, odtOpt
        };

        cmd.SetAction(async (parseResult, ct) =>
        {
            int? elevationCode = CommandHelpers.CheckElevation(parseResult, globals, services, rawArgs);
            if (elevationCode.HasValue)
            {
                return elevationCode.Value;
            }

            using CancellationTokenSource timeoutCts = CommandHelpers.CreateTimeoutTokenSource(parseResult, globals, ct);
            IProgress<ProgressEvent> progress = CommandHelpers.CreateProgressReporter(parseResult, globals, streamNdjson: false);

            OperationResult result = await services.Modify.UninstallAsync(
                all: parseResult.GetValue(allOpt),
                forceAppShutdown: true,
                requireElevation: !parseResult.GetValue(globals.NoElevate),
                odtSetupPath: parseResult.GetValue(odtOpt),
                proxyUrl: parseResult.GetValue(globals.Proxy),
                dryRun: parseResult.GetValue(globals.DryRun),
                progress: progress,
                cancellationToken: timeoutCts.Token).ConfigureAwait(false);

            if (result.Success && parseResult.GetValue(cleanLeftoversOpt) && !parseResult.GetValue(globals.DryRun))
            {
                await services.Audit.CleanLeftoversAsync(includeOdtToolsCache: false, timeoutCts.Token)
                    .ConfigureAwait(false);
            }

            return CommandHelpers.WriteResult(parseResult, globals, result);
        });

        return cmd;
    }
}
