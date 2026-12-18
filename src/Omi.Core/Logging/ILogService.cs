namespace Omi.Core.Logging;

/// <summary>
/// Structured per-operation logger injected across all <c>Omi.Core</c> services.
/// </summary>
public interface ILogService
{
    /// <summary>Full path to the active log file.</summary>
    string LogFilePath { get; }

    /// <summary>Writes an informational log entry.</summary>
    void LogInfo(string message);

    /// <summary>Writes a warning log entry.</summary>
    void LogWarn(string message);

    /// <summary>Writes an error log entry.</summary>
    void LogError(string message);

    /// <summary>Writes a log entry with an explicit severity level.</summary>
    void Log(string level, string message);
}
