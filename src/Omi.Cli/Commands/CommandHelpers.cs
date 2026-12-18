using System.CommandLine;
using Omi.Cli.Output;
using Omi.Core.Configuration;
using Omi.Core.Models;
using Omi.Core.Services;
using Omi.Core.StateMachine;

namespace Omi.Cli.Commands;

/// <summary>
/// Shared CLI argument translation, elevation, timeout, and output formatting helpers.
/// </summary>
internal static class CommandHelpers
{
    public static IReadOnlyList<string> SplitCsv(IEnumerable<string>? values)
    {
        if (values is null)
        {
            return [];
        }

        List<string> items = [];
        foreach (string value in values)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            foreach (string part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                items.Add(part);
            }
        }

        return items;
    }

    public static bool TryBuildConfiguration(
        string? product,
        string? channel,
        string? arch,
        IEnumerable<string>? languages,
        IEnumerable<string>? excludes,
        string? preset,
        out ConfigurationModel? model,
        out OperationResult? error)
    {
        model = null;
        error = null;

        IReadOnlyList<string> parsedLangs = SplitCsv(languages);
        IReadOnlyList<string> parsedExcludes = SplitCsv(excludes);

        try
        {
            if (!string.IsNullOrWhiteSpace(channel) && ProductCatalog.FindChannel(channel) is null)
            {
                error = OperationResult.Fail(ExitCode.BadArgs, $"Unknown Office update channel '{channel}'.");
                return false;
            }

            if (!string.IsNullOrWhiteSpace(preset))
            {
                model = PresetService.Expand(
                    presetName: preset,
                    product: product,
                    channel: channel,
                    arch: arch,
                    languages: parsedLangs.Count > 0 ? parsedLangs : null,
                    customExcludeApps: parsedExcludes.Count > 0 ? parsedExcludes : null);
            }
            else
            {
                model = new ConfigurationModel
                {
                    Product = string.IsNullOrWhiteSpace(product) ? ProductCatalog.DefaultProductId : product.Trim(),
                    Channel = string.IsNullOrWhiteSpace(channel)
                        ? ProductCatalog.DefaultChannel
                        : ProductCatalog.FindChannel(channel)?.OdtValue ?? channel.Trim(),
                    Arch = string.IsNullOrWhiteSpace(arch) ? ProductCatalog.DefaultArch : ProductCatalog.NormalizeArch(arch),
                    Languages = parsedLangs.Count > 0
                        ? [.. parsedLangs]
                        : [ProductCatalog.DefaultLanguage, ProductCatalog.MatchOsLanguage],
                    ExcludeApps = parsedExcludes.Select(ExcludeAppIds.Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                };
            }

            return true;
        }
        catch (ArgumentException ex)
        {
            error = OperationResult.Fail(ExitCode.BadArgs, ex.Message);
            return false;
        }
    }

    public static bool TryParseOptimizationMode(string? raw, out OptimizationMode mode)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            mode = OptimizationMode.Standard;
            return true;
        }

        switch (raw.Trim().ToLowerInvariant())
        {
            case "none":
                mode = OptimizationMode.None;
                return true;
            case "standard":
                mode = OptimizationMode.Standard;
                return true;
            case "aggressive":
                mode = OptimizationMode.Aggressive;
                return true;
            default:
                mode = OptimizationMode.Standard;
                return false;
        }
    }

    public static bool TryParseTelemetryScope(string? raw, out TelemetryScope scope)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            scope = TelemetryScope.Both;
            return true;
        }

        switch (raw.Trim().ToLowerInvariant())
        {
            case "user":
                scope = TelemetryScope.User;
                return true;
            case "machine":
                scope = TelemetryScope.Machine;
                return true;
            case "both":
                scope = TelemetryScope.Both;
                return true;
            default:
                scope = TelemetryScope.Both;
                return false;
        }
    }

    public static IProgress<ProgressEvent> CreateProgressReporter(
        ParseResult parseResult,
        GlobalOptions globals,
        bool streamNdjson)
    {
        TextWriter stdout = parseResult.InvocationConfiguration.Output;
        bool json = parseResult.GetValue(globals.Json);
        bool quiet = parseResult.GetValue(globals.Quiet);
        bool verbose = parseResult.GetValue(globals.Verbose);

        return new SynchronousProgress(evt =>
        {
            if (json && streamNdjson)
            {
                stdout.WriteLine(JsonFormatter.FormatProgressEvent(evt));
            }
            else if (!json)
            {
                TextFormatter.WriteProgress(stdout, evt, quiet, verbose);
            }
        });
    }

    public static int WriteResult(ParseResult parseResult, GlobalOptions globals, OperationResult result)
    {
        TextWriter stdout = parseResult.InvocationConfiguration.Output;
        TextWriter stderr = parseResult.InvocationConfiguration.Error;
        bool json = parseResult.GetValue(globals.Json);
        bool quiet = parseResult.GetValue(globals.Quiet);
        bool verbose = parseResult.GetValue(globals.Verbose);

        if (json)
        {
            stdout.WriteLine(JsonFormatter.FormatResult(result));
        }
        else
        {
            TextFormatter.WriteResult(stdout, stderr, result, quiet, verbose);
        }

        return (int)result.ExitCode;
    }

    public static int? CheckElevation(
        ParseResult parseResult,
        GlobalOptions globals,
        OmiCliServices services,
        IReadOnlyList<string> rawArgs)
    {
        bool dryRun = parseResult.GetValue(globals.DryRun);
        if (dryRun)
        {
            return null;
        }

        bool noElevate = parseResult.GetValue(globals.NoElevate);
        int? relaunchCode = services.Elevation.EnsureElevatedOrRelaunch(rawArgs, noElevate);
        if (relaunchCode.HasValue)
        {
            if (relaunchCode.Value == (int)ExitCode.ElevationRequired)
            {
                OperationResult err = OperationResult.Fail(
                    ExitCode.ElevationRequired,
                    "Administrator elevation is required. Re-run elevated or remove --no-elevate.");
                return WriteResult(parseResult, globals, err);
            }

            return relaunchCode.Value;
        }

        return null;
    }

    public static CancellationTokenSource CreateTimeoutTokenSource(
        ParseResult parseResult,
        GlobalOptions globals,
        CancellationToken outerToken)
    {
        int seconds = parseResult.GetValue(globals.TimeoutSeconds);
        CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(outerToken);
        if (seconds > 0)
        {
            cts.CancelAfter(TimeSpan.FromSeconds(seconds));
        }

        return cts;
    }

    private sealed class SynchronousProgress(Action<ProgressEvent> onReport) : IProgress<ProgressEvent>
    {
        public void Report(ProgressEvent value) => onReport(value);
    }
}
