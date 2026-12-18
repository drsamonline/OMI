using System.CommandLine;
using Omi.Core.Configuration;
using Omi.Core.Models;
using Omi.Core.StateMachine;

namespace Omi.Cli.Commands;

/// <summary>
/// Builds the <c>omi-cli install</c> command.
/// </summary>
public static class InstallCommand
{
    public static Command Create(GlobalOptions globals, OmiCliServices services, IReadOnlyList<string> rawArgs)
    {
        Option<string?> productOpt = new("--product") { Description = "Office Product ID." };
        Option<string?> channelOpt = new("--channel") { Description = "Update channel name or GUID." };
        Option<string?> archOpt = new("--arch") { Description = "Architecture: x64|64 or x86|32." };
        Option<string[]> langOpt = new("--lang") { Description = "BCP-47 language tag(s) or MatchOS." };
        Option<string[]> excludeOpt = new("--exclude") { Description = "ExcludeApp ID(s) to omit." };
        Option<string?> cacheOpt = new("--cache") { Description = "Download cache directory." };
        Option<string?> fromCacheOpt = new("--from-cache") { Description = "Install offline from an existing cache directory." };
        Option<string?> presetOpt = new("--preset") { Description = "Preset name: full, barebones, or custom." };
        Option<string?> optimizeOpt = new("--optimize") { Description = "Post-install telemetry strip: none, standard, or aggressive." };
        Option<string?> odtOpt = new("--odt") { Description = "Explicit path to ODT setup.exe." };
        Option<string?> opIdOpt = new("--op-id") { Description = "Operation ID for resuming an interrupted install." };
        Option<bool> removeMsiOpt = new("--remove-msi") { Description = "Emit <RemoveMSI /> to remove legacy MSI Office before installing C2R." };
        Option<string?> targetVersionOpt = new("--target-version") { Description = "Optional ODT build pin (e.g. 16.0.17928.20156)." };

        Command cmd = new("install", "Download, install, and optionally optimize Microsoft Office.")
        {
            productOpt, channelOpt, archOpt, langOpt, excludeOpt,
            cacheOpt, fromCacheOpt, presetOpt, optimizeOpt, odtOpt, opIdOpt,
            removeMsiOpt, targetVersionOpt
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

            if (!CommandHelpers.TryBuildConfiguration(
                parseResult.GetValue(productOpt),
                parseResult.GetValue(channelOpt),
                parseResult.GetValue(archOpt),
                parseResult.GetValue(langOpt),
                parseResult.GetValue(excludeOpt),
                parseResult.GetValue(presetOpt),
                out ConfigurationModel? model,
                out OperationResult? buildError) || model is null)
            {
                return CommandHelpers.WriteResult(
                    parseResult,
                    globals,
                    buildError ?? OperationResult.Fail(ExitCode.BadArgs, "Invalid configuration."));
            }

            model.RemoveMsi = parseResult.GetValue(removeMsiOpt);
            model.TargetVersion = parseResult.GetValue(targetVersionOpt);

            int? elevationCode = CommandHelpers.CheckElevation(parseResult, globals, services, rawArgs);
            if (elevationCode.HasValue)
            {
                return elevationCode.Value;
            }

            using CancellationTokenSource timeoutCts = CommandHelpers.CreateTimeoutTokenSource(parseResult, globals, ct);
            IProgress<ProgressEvent> progress = CommandHelpers.CreateProgressReporter(parseResult, globals, streamNdjson: false);

            InstallRequest request = new(
                Configuration: model,
                OperationId: parseResult.GetValue(opIdOpt),
                CacheDirectory: parseResult.GetValue(cacheOpt),
                FromCacheDirectory: parseResult.GetValue(fromCacheOpt),
                OdtSetupPath: parseResult.GetValue(odtOpt),
                ProxyUrl: parseResult.GetValue(globals.Proxy),
                Optimize: mode,
                RequireElevation: !parseResult.GetValue(globals.NoElevate),
                CheckNetwork: true,
                DownloadOnly: false,
                DryRun: parseResult.GetValue(globals.DryRun));

            OperationResult result = await services.Install.ExecuteAsync(request, progress, timeoutCts.Token)
                .ConfigureAwait(false);
            return CommandHelpers.WriteResult(parseResult, globals, result);
        });

        return cmd;
    }
}
