using Omi.Core.Models;
using Omi.Core.StateMachine;

namespace Omi.Cli.Output;

/// <summary>
/// Formats <see cref="OperationResult"/> and <see cref="ProgressEvent"/> for human-readable console output.
/// </summary>
public static class TextFormatter
{
    /// <summary>
    /// Writes a progress line to <paramref name="writer"/> unless suppressed by <paramref name="quiet"/>.
    /// </summary>
    public static void WriteProgress(TextWriter writer, ProgressEvent evt, bool quiet, bool verbose)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(evt);

        if (quiet)
        {
            return;
        }

        string sub = verbose && !string.IsNullOrWhiteSpace(evt.SubStep) ? $" ({evt.SubStep})" : string.Empty;
        writer.WriteLine($"[{evt.Percent,3}%] {evt.Step}{sub}: {evt.Message}");
    }

    /// <summary>
    /// Writes the final <see cref="OperationResult"/> summary to stdout/stderr.
    /// </summary>
    public static void WriteResult(
        TextWriter stdout,
        TextWriter stderr,
        OperationResult result,
        bool quiet,
        bool verbose)
    {
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);
        ArgumentNullException.ThrowIfNull(result);

        TextWriter target = result.Success ? stdout : stderr;
        if (!quiet || !result.Success)
        {
            string status = result.Success ? "OK" : $"ERROR ({(int)result.ExitCode} {result.ExitCode})";
            target.WriteLine($"{status}: {result.Message}");
        }

        if (verbose && !quiet && result.Details is { Count: > 0 })
        {
            foreach (KeyValuePair<string, string> pair in result.Details)
            {
                if (!string.IsNullOrEmpty(pair.Value))
                {
                    target.WriteLine($"  {pair.Key}: {pair.Value}");
                }
            }
        }
    }
}
