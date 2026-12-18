namespace Omi.Core.Native;

/// <summary>
/// Abstraction over external process execution (<c>setup.exe</c>, <c>OfficeC2RClient.exe</c>, <c>schtasks.exe</c>).
/// </summary>
public interface IProcessRunner
{
    /// <summary>
    /// Executes <paramref name="fileName"/> with explicit <paramref name="arguments"/> (never via <c>cmd /c</c>).
    /// </summary>
    Task<ProcessRunResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string? workingDirectory = null,
        CancellationToken cancellationToken = default);
}
