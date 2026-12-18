using System.CommandLine;

namespace Omi.Cli.Commands;

/// <summary>
/// Global recursive CLI options defined in <c>plan.md §7.2</c>.
/// </summary>
public sealed class GlobalOptions
{
    public Option<bool> Json { get; } = new("--json")
    {
        Description = "Emit machine-readable JSON or NDJSON event output.",
        Recursive = true
    };

    public Option<bool> Quiet { get; } = new("--quiet")
    {
        Description = "Suppress non-essential console output.",
        Recursive = true
    };

    public Option<bool> Verbose { get; } = new("--verbose")
    {
        Description = "Include detailed progress sub-steps and diagnostics.",
        Recursive = true
    };

    public Option<string?> LogPath { get; } = new("--log")
    {
        Description = "Override log directory or file path.",
        Recursive = true
    };

    public Option<bool> NoElevate { get; } = new("--no-elevate")
    {
        Description = "Do not prompt for UAC elevation; fail with exit code 4 if elevation is required.",
        Recursive = true
    };

    public Option<string?> Proxy { get; } = new("--proxy")
    {
        Description = "Explicit HTTP/HTTPS proxy URL.",
        Recursive = true
    };

    public Option<int> TimeoutSeconds { get; } = new("--timeout")
    {
        Description = "Operation timeout in seconds (0 = unlimited).",
        Recursive = true,
        DefaultValueFactory = _ => 0
    };

    public Option<bool> DryRun { get; } = new("--dry-run")
    {
        Description = "Plan and validate without modifying Office or system state.",
        Recursive = true
    };

    public void AddTo(RootCommand root)
    {
        root.Add(Json);
        root.Add(Quiet);
        root.Add(Verbose);
        root.Add(LogPath);
        root.Add(NoElevate);
        root.Add(Proxy);
        root.Add(TimeoutSeconds);
        root.Add(DryRun);
    }
}
