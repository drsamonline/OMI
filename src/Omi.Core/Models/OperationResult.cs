namespace Omi.Core.Models;

/// <summary>
/// Uniform result returned by all <c>Omi.Core</c> service entry points (no exceptions for control flow).
/// </summary>
/// <param name="Success">Whether the operation succeeded.</param>
/// <param name="ExitCode">Standardized exit code from <see cref="ExitCode"/>.</param>
/// <param name="Message">Human-readable summary of the outcome.</param>
/// <param name="Details">Optional structured metadata for logging, CLI JSON output, or diagnostics.</param>
public sealed record OperationResult(
    bool Success,
    ExitCode ExitCode,
    string Message,
    IReadOnlyDictionary<string, string>? Details = null)
{
    /// <summary>
    /// Creates a successful <see cref="OperationResult"/> with <see cref="ExitCode.Success"/>.
    /// </summary>
    public static OperationResult Ok(string message, IReadOnlyDictionary<string, string>? details = null)
    {
        return new OperationResult(true, ExitCode.Success, message, details);
    }

    /// <summary>
    /// Creates a failed <see cref="OperationResult"/> with the specified <paramref name="exitCode"/>.
    /// </summary>
    public static OperationResult Fail(
        ExitCode exitCode,
        string message,
        IReadOnlyDictionary<string, string>? details = null)
    {
        ExitCode resolved = exitCode == ExitCode.Success ? ExitCode.GenericFailure : exitCode;
        return new OperationResult(false, resolved, message, details);
    }
}
