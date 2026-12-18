using System.CommandLine;
using Omi.Core.Models;

namespace Omi.Cli.Commands;

/// <summary>
/// Builds the <c>omi-cli channel --set &lt;ch&gt; | --get</c> command.
/// </summary>
public static class ChannelCommand
{
    public static Command Create(GlobalOptions globals, OmiCliServices services, IReadOnlyList<string> rawArgs)
    {
        Option<string?> setOpt = new("--set") { Description = "Target update channel name or GUID." };
        Option<bool> getOpt = new("--get") { Description = "Read current Click-to-Run update channel." };

        Command cmd = new("channel", "Get or switch the Click-to-Run Office update channel.")
        {
            setOpt, getOpt
        };

        cmd.SetAction(async (parseResult, ct) =>
        {
            string? targetChannel = parseResult.GetValue(setOpt);
            bool get = parseResult.GetValue(getOpt);

            if (string.IsNullOrWhiteSpace(targetChannel) && !get)
            {
                return CommandHelpers.WriteResult(
                    parseResult,
                    globals,
                    OperationResult.Fail(ExitCode.BadArgs, "Specify --get or --set <channel>."));
            }

            if (!string.IsNullOrWhiteSpace(targetChannel) && get)
            {
                return CommandHelpers.WriteResult(
                    parseResult,
                    globals,
                    OperationResult.Fail(ExitCode.BadArgs, "Specify either --get or --set, not both."));
            }

            if (get)
            {
                OperationResult current = services.Channel.GetCurrentChannel();
                return CommandHelpers.WriteResult(parseResult, globals, current);
            }

            int? elevationCode = CommandHelpers.CheckElevation(parseResult, globals, services, rawArgs);
            if (elevationCode.HasValue)
            {
                return elevationCode.Value;
            }

            using CancellationTokenSource timeoutCts = CommandHelpers.CreateTimeoutTokenSource(parseResult, globals, ct);
            bool dryRun = parseResult.GetValue(globals.DryRun);
            string resolvedChannel = targetChannel ?? string.Empty;
            OperationResult result = await services.Channel.SetAsync(
                new ChannelRequest(resolvedChannel, TriggerUpdate: !dryRun, DryRun: dryRun),
                timeoutCts.Token).ConfigureAwait(false);
            return CommandHelpers.WriteResult(parseResult, globals, result);
        });

        return cmd;
    }
}
