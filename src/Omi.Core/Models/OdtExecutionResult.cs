namespace Omi.Core.Models;

/// <summary>
/// Result of invoking Microsoft Office Deployment Tool <c>setup.exe</c>.
/// </summary>
/// <param name="Success">Whether <c>setup.exe</c> exited with code <c>0</c>.</param>
/// <param name="ProcessExitCode">Raw process exit code from <c>setup.exe</c>.</param>
/// <param name="SetupExePath">Full path to the <c>setup.exe</c> binary that was executed.</param>
/// <param name="ConfigXmlPath">Full path to the generated <c>configuration.xml</c> passed to ODT.</param>
/// <param name="LogDirectory">ODT logging directory configured in the XML.</param>
/// <param name="StandardOutput">Captured standard output.</param>
/// <param name="StandardError">Captured standard error.</param>
public sealed record OdtExecutionResult(
    bool Success,
    int ProcessExitCode,
    string SetupExePath,
    string ConfigXmlPath,
    string LogDirectory,
    string StandardOutput,
    string StandardError);
