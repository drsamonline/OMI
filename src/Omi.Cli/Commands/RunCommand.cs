using System.CommandLine;
using Omi.Core.Configuration;
using Omi.Core.Models;
using Omi.Core.StateMachine;

namespace Omi.Cli.Commands;

/// <summary>
/// Builds the <c>omi-cli run &lt;operation&gt;</c> command streaming NDJSON progress events per <c>plan.md §7.4</c>.
/// </summary>
public static class RunCommand
{
    public static Command Create(GlobalOptions globals, OmiCliServices services, IReadOnlyList<string> rawArgs)
    {
        Argument<string> opArg = new("operation")
        {
            Description = "Operation to stream: install, download, modify, or uninstall."
        };
        Option<string?> productOpt = new("--product") { Description = "Office Product ID." };
        Option<string?> channelOpt = new("--channel") { Description = "Update channel name or GUID." };
        Option<string?> archOpt = new("--arch") { Description = "Architecture: x64|64 or x86|32." };
        Option<string[]> langOpt = new("--lang") { Description = "BCP-47 language tag(s) or MatchOS." };
        Option<string[]> excludeOpt = new("--exclude") { Description = "ExcludeApp ID(s)." };
        Option<string?> presetOpt = new("--preset") { Description = "Preset name: full, barebones, or custom." };
        Option<string?> optimizeOpt = new("--optimize") { Description = "Optimization mode: none, standard, aggressive." };
        Option<string?> cacheOpt = new("--cache") { Description = "Download cache directory." };
        Option<string?> fromCacheOpt = new("--from-cache") { Description = "Offline cache source directory." };
        Option<string[]> addOpt = new("--add") { Description = "App ID(s) to add (modify)." };
        Option<string[]> removeOpt = new("--remove") { Description = "App ID(s) to remove (modify)." };
        Option<bool> removeMsiOpt = new("--remove-msi") { Description = "Emit <RemoveMSI /> before C2R install." };
        Option<string?> targetVersionOpt = new("--target-version") { Description = "Optional ODT build pin (e.g. 16.0.17928.20156)." };

        Command cmd = new("run", "Execute an operation and stream NDJSON progress events on stdout.")
        {
            opArg, productOpt, channelOpt, archOpt, langOpt, excludeOpt,
            presetOpt, optimizeOpt, cacheOpt, fromCacheOpt, addOpt, removeOpt,
            removeMsiOpt, targetVersionOpt
        };

        cmd.SetAction(async (parseResult, ct) =>
        {
            string op = (parseResult.GetValue(opArg) ?? string.Empty).Trim().ToLowerInvariant();
            bool streamNdjson = parseResult.GetValue(globals.Json);
            IProgress<ProgressEvent> progress = CommandHelpers.CreateProgressReporter(parseResult, globals, streamNdjson);
            using CancellationTokenSource timeoutCts = CommandHelpers.CreateTimeoutTokenSource(parseResult, globals, ct);

            if (!CommandHelpers.TryParseOptimizationMode(parseResult.GetValue(optimizeOpt), out OptimizationMode mode))
            {
                return CommandHelpers.WriteResult(
                    parseResult,
                    globals,
                    OperationResult.Fail(ExitCode.BadArgs, "Invalid --optimize value."));
            }

            switch (op)
            {
                case "install" or "download":
                {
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

                    bool downloadOnly = op == "download";
                    if (!downloadOnly)
                    {
                        int? code = CommandHelpers.CheckElevation(parseResult, globals, services, rawArgs);
                        if (code.HasValue)
                        {
                            return code.Value;
                        }
                    }

                    InstallRequest req = new(
                        Configuration: model,
                        CacheDirectory: parseResult.GetValue(cacheOpt),
                        FromCacheDirectory: parseResult.GetValue(fromCacheOpt),
                        ProxyUrl: parseResult.GetValue(globals.Proxy),
                        Optimize: downloadOnly ? OptimizationMode.None : mode,
                        RequireElevation: !downloadOnly && !parseResult.GetValue(globals.NoElevate),
                        DownloadOnly: downloadOnly,
                        DryRun: parseResult.GetValue(globals.DryRun));

                    OperationResult result = await services.Install.ExecuteAsync(req, progress, timeoutCts.Token)
                        .ConfigureAwait(false);
                    return CommandHelpers.WriteResult(parseResult, globals, result);
                }

                case "modify":
                {
                    int? code = CommandHelpers.CheckElevation(parseResult, globals, services, rawArgs);
                    if (code.HasValue)
                    {
                        return code.Value;
                    }

                    ModifyRequest req = new(
                        AddApps: CommandHelpers.SplitCsv(parseResult.GetValue(addOpt)),
                        RemoveApps: CommandHelpers.SplitCsv(parseResult.GetValue(removeOpt)),
                        Channel: parseResult.GetValue(channelOpt),
                        Optimize: mode,
                        ProxyUrl: parseResult.GetValue(globals.Proxy),
                        RequireElevation: !parseResult.GetValue(globals.NoElevate),
                        DryRun: parseResult.GetValue(globals.DryRun));

                    OperationResult result = await services.Modify.ModifyAsync(req, progress, timeoutCts.Token)
                        .ConfigureAwait(false);
                    return CommandHelpers.WriteResult(parseResult, globals, result);
                }

                case "uninstall":
                {
                    int? code = CommandHelpers.CheckElevation(parseResult, globals, services, rawArgs);
                    if (code.HasValue)
                    {
                        return code.Value;
                    }

                    OperationResult result = await services.Modify.UninstallAsync(
                        all: true,
                        requireElevation: !parseResult.GetValue(globals.NoElevate),
                        proxyUrl: parseResult.GetValue(globals.Proxy),
                        dryRun: parseResult.GetValue(globals.DryRun),
                        progress: progress,
                        cancellationToken: timeoutCts.Token).ConfigureAwait(false);
                    return CommandHelpers.WriteResult(parseResult, globals, result);
                }

                default:
                    return CommandHelpers.WriteResult(
                        parseResult,
                        globals,
                        OperationResult.Fail(
                            ExitCode.BadArgs,
                            $"Unsupported run operation '{op}'. Expected: install, download, modify, or uninstall."));
            }
        });

        return cmd;
    }
}
