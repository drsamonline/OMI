namespace Omi.Core.Native;

/// <summary>
/// Invokes <c>schtasks.exe</c> directly via <see cref="IProcessRunner"/> without shell wrapping.
/// </summary>
public sealed class SchtasksInterop : ISchtasksRunner
{
    private const string SchtasksExe = "schtasks.exe";
    private readonly IProcessRunner _processRunner;

    /// <summary>
    /// Initializes a new <see cref="SchtasksInterop"/>.
    /// </summary>
    public SchtasksInterop(IProcessRunner processRunner)
    {
        ArgumentNullException.ThrowIfNull(processRunner);
        _processRunner = processRunner;
    }

    /// <inheritdoc />
    public async Task<bool> TaskExistsAsync(string taskName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(taskName);
        ProcessRunResult result = await _processRunner.RunAsync(
            SchtasksExe,
            ["/Query", "/TN", taskName],
            workingDirectory: null,
            cancellationToken).ConfigureAwait(false);
        return result.ExitCode == 0;
    }

    /// <inheritdoc />
    public Task<ProcessRunResult> ChangeTaskStateAsync(
        string taskName,
        bool enable,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(taskName);
        string flag = enable ? "/ENABLE" : "/DISABLE";
        return _processRunner.RunAsync(
            SchtasksExe,
            ["/Change", "/TN", taskName, flag],
            workingDirectory: null,
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<ProcessRunResult> DeleteTaskAsync(string taskName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(taskName);
        return _processRunner.RunAsync(
            SchtasksExe,
            ["/Delete", "/TN", taskName, "/F"],
            workingDirectory: null,
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<ProcessRunResult> CreateMonthlyTaskAsync(
        string taskName,
        string taskRunCommand,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(taskName);
        ArgumentException.ThrowIfNullOrWhiteSpace(taskRunCommand);
        return _processRunner.RunAsync(
            SchtasksExe,
            ["/Create", "/TN", taskName, "/TR", taskRunCommand, "/SC", "MONTHLY", "/D", "1", "/ST", "03:00", "/RL", "HIGHEST", "/F"],
            workingDirectory: null,
            cancellationToken);
    }
}
