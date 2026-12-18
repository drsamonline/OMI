using System.Globalization;
using System.Text;
using Omi.Core.Native;

namespace Omi.Core.Logging;

/// <summary>
/// Thread-safe structured file logger writing to <c>%LOCALAPPDATA%\OMI\logs\&lt;timestamp&gt;-&lt;op&gt;.log</c>.
/// </summary>
public sealed class LogService : ILogService, IDisposable
{
    private readonly object _sync = new();
    private readonly StreamWriter _writer;
    private bool _disposed;

    /// <summary>
    /// Initializes a new <see cref="LogService"/> for the specified operation name.
    /// </summary>
    /// <param name="operationName">Short operation slug (for example, <c>download</c> or <c>install</c>).</param>
    /// <param name="logDirectory">Optional log directory override; defaults to <c>%LOCALAPPDATA%\OMI\logs</c>.</param>
    /// <param name="timestampUtc">Optional deterministic timestamp for testing.</param>
    public LogService(
        string operationName = "omi",
        string? logDirectory = null,
        DateTimeOffset? timestampUtc = null)
    {
        string safeOp = SanitizeOperationName(operationName);
        if (!string.IsNullOrWhiteSpace(logDirectory)
            && (logDirectory.Trim().EndsWith(".log", StringComparison.OrdinalIgnoreCase)
                || logDirectory.Trim().EndsWith(".txt", StringComparison.OrdinalIgnoreCase)))
        {
            LogFilePath = Path.GetFullPath(logDirectory.Trim());
            string? parentDir = Path.GetDirectoryName(LogFilePath);
            if (!string.IsNullOrWhiteSpace(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }
        }
        else
        {
            string directory = string.IsNullOrWhiteSpace(logDirectory)
                ? GetDefaultLogDirectory()
                : logDirectory.Trim();

            Directory.CreateDirectory(directory);

            DateTimeOffset now = timestampUtc ?? DateTimeOffset.UtcNow;
            string stamp = now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            LogFilePath = Path.Combine(directory, $"{stamp}-{safeOp}.log");
        }

        FileStream stream = new(LogFilePath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        _writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
        {
            AutoFlush = true
        };
    }

    /// <inheritdoc />
    public string LogFilePath { get; }

    /// <summary>
    /// Returns the default OMI log directory (<c>%LOCALAPPDATA%\OMI\logs</c>).
    /// </summary>
    public static string GetDefaultLogDirectory() => OmiPaths.GetLocalAppDataDirectory("logs");

    /// <inheritdoc />
    public void LogInfo(string message) => Log("INFO", message);

    /// <inheritdoc />
    public void LogWarn(string message) => Log("WARN", message);

    /// <inheritdoc />
    public void LogError(string message) => Log("ERROR", message);

    /// <inheritdoc />
    public void Log(string level, string message)
    {
        string normalizedLevel = string.IsNullOrWhiteSpace(level) ? "INFO" : level.Trim().ToUpperInvariant();
        string sanitizedMessage = (message ?? string.Empty).Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal);
        string line = string.Create(
            CultureInfo.InvariantCulture,
            $"{DateTimeOffset.UtcNow:yyyy-MM-ddTHH:mm:ss.fffZ} [{normalizedLevel}] {sanitizedMessage}");

        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _writer.WriteLine(line);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _writer.Dispose();
        }
    }

    private static string SanitizeOperationName(string? operationName)
    {
        if (string.IsNullOrWhiteSpace(operationName))
        {
            return "omi";
        }

        string result = OmiPaths.SanitizeFileNameSegment(operationName, replaceDotsAndSlashes: false, lowercase: true);
        return string.IsNullOrEmpty(result) ? "omi" : result;
    }
}
