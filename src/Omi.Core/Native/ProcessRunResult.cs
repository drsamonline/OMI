namespace Omi.Core.Native;

/// <summary>
/// Captured output and exit code from an external process invocation.
/// </summary>
/// <param name="ExitCode">Process exit code.</param>
/// <param name="StandardOutput">Captured stdout text.</param>
/// <param name="StandardError">Captured stderr text.</param>
public sealed record ProcessRunResult(
    int ExitCode,
    string StandardOutput,
    string StandardError);
