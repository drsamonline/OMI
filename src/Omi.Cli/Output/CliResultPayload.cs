namespace Omi.Cli.Output;

/// <summary>
/// Trim-safe JSON DTO representing a CLI <c>OperationResult</c> response.
/// </summary>
public sealed record CliResultPayload(
    bool Success,
    int ExitCode,
    string ExitCodeName,
    string Message,
    IReadOnlyDictionary<string, string>? Details);
