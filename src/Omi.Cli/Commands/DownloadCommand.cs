using System.CommandLine;
using Omi.Core.Configuration;
using Omi.Core.Models;
using Omi.Core.StateMachine;

namespace Omi.Cli.Commands;

/// <summary>
/// Builds the <c>omi-cli download</c> command.
/// </summary>
public static class DownloadCommand
{
    public static Command Create(GlobalOptions globals, OmiCliServices services)
    {
        Option<string?> productOpt = new("--product") { Description = "Office Product ID (default O365ProPlusRetail)." };
        Option<string?> channelOpt = new("--channel") { Description = "Update channel name or GUID." };
        Option<string?> archOpt = new("--arch") { Description = "Architecture: x64|64 or x86|32." };
        Option<string[]> langOpt = new("--lang") { Description = "BCP-47 language tag(s) or MatchOS." };
        Option<string[]> excludeOpt = new("--exclude") { Description = "ExcludeApp ID(s) to omit." };
        Option<string?> cacheOpt = new("--cache") { Description = "Local cache destination directory." };
        Option<string?> odtOpt = new("--odt") { Description = "Explicit path to ODT setup.exe." };
        Option<string?> opIdOpt = new("--op-id") { Description = "Operation ID for resuming an interrupted download." };

        Command cmd = new("download", "Download Office installation payload without installing.")
        {
            productOpt, channelOpt, archOpt, langOpt, excludeOpt, cacheOpt, odtOpt, opIdOpt
        };

        cmd.SetAction(async (parseResult, ct) =>
        {
            if (!CommandHelpers.TryBuildConfiguration(
                parseResult.GetValue(productOpt),
                parseResult.GetValue(channelOpt),
                parseResult.GetValue(archOpt),
                parseResult.GetValue(langOpt),
                parseResult.GetValue(excludeOpt),
                preset: null,
                out ConfigurationModel? model,
                out OperationResult? buildError) || model is null)
            {
                return CommandHelpers.WriteResult(
                    parseResult,
                    globals,
                    buildError ?? OperationResult.Fail(ExitCode.BadArgs, "Invalid configuration."));
            }

            using CancellationTokenSource timeoutCts = CommandHelpers.CreateTimeoutTokenSource(parseResult, globals, ct);
            IProgress<ProgressEvent> progress = CommandHelpers.CreateProgressReporter(parseResult, globals, streamNdjson: false);

            InstallRequest request = new(
                Configuration: model,
                OperationId: parseResult.GetValue(opIdOpt),
                CacheDirectory: parseResult.GetValue(cacheOpt),
                OdtSetupPath: parseResult.GetValue(odtOpt),
                ProxyUrl: parseResult.GetValue(globals.Proxy),
                Optimize: OptimizationMode.None,
                RequireElevation: false,
                CheckNetwork: true,
                DownloadOnly: true,
                DryRun: parseResult.GetValue(globals.DryRun));

            OperationResult result = await services.Install.ExecuteAsync(request, progress, timeoutCts.Token)
                .ConfigureAwait(false);
            return CommandHelpers.WriteResult(parseResult, globals, result);
        });

        return cmd;
    }
}
