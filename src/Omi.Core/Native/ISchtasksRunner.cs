namespace Omi.Core.Native;

/// <summary>
/// Abstraction over Windows Task Scheduler (<c>schtasks.exe</c>) operations.
/// </summary>
public interface ISchtasksRunner
{
    /// <summary>
    /// Checks whether the scheduled task <paramref name="taskName"/> exists.
    /// </summary>
    Task<bool> TaskExistsAsync(string taskName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Enables or disables <paramref name="taskName"/> via <c>schtasks /Change</c>.
    /// </summary>
    Task<ProcessRunResult> ChangeTaskStateAsync(
        string taskName,
        bool enable,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Permanently deletes <paramref name="taskName"/> via <c>schtasks /Delete /F</c>.
    /// </summary>
    Task<ProcessRunResult> DeleteTaskAsync(string taskName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates or updates a monthly scheduled task running <paramref name="taskRunCommand"/>.
    /// </summary>
    Task<ProcessRunResult> CreateMonthlyTaskAsync(
        string taskName,
        string taskRunCommand,
        CancellationToken cancellationToken = default);
}
