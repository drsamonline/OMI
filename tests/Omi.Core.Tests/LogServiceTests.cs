using FluentAssertions;
using Omi.Core.Logging;

namespace Omi.Core.Tests;

public sealed class LogServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"omi-log-tests-{Guid.NewGuid():N}");

    [Fact]
    public void LogWritesTimestampedLinesAndSanitizesOperationName()
    {
        DateTimeOffset fixedTime = new(2026, 12, 15, 10, 20, 30, TimeSpan.Zero);
        string logPath;

        using (LogService log = new("Install / ODT", _tempDir, fixedTime))
        {
            logPath = log.LogFilePath;
            log.LogInfo("Starting\nstep 1");
            log.LogWarn("Warning\rmessage");
            log.LogError("Error detail");
        }

        Path.GetFileName(logPath).Should().Be("20261215-102030-install---odt.log");
        string[] lines = File.ReadAllLines(logPath);
        lines.Should().HaveCount(3);
        lines[0].Should().Contain("[INFO] Starting step 1");
        lines[1].Should().Contain("[WARN] Warning message");
        lines[2].Should().Contain("[ERROR] Error detail");
    }

    [Fact]
    public void LogAcceptsExplicitLogFilePath()
    {
        string explicitFile = Path.Combine(_tempDir, "nested", "custom-run.log");
        using (LogService log = new("cli", explicitFile))
        {
            log.LogFilePath.Should().Be(explicitFile);
            log.LogInfo("Custom path ok");
        }

        File.Exists(explicitFile).Should().BeTrue();
        File.ReadAllText(explicitFile).Should().Contain("[INFO] Custom path ok");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
