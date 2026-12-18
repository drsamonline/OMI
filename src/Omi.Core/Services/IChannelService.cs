using Omi.Core.Models;

namespace Omi.Core.Services;

/// <summary>
/// Reads and switches Click-to-Run Office update channels per <c>plan.md §5.6</c>.
/// </summary>
public interface IChannelService
{
    /// <summary>
    /// Reads <c>UpdateChannel</c> and <c>UpdateChannelId</c> from Click-to-Run configuration.
    /// </summary>
    OperationResult GetCurrentChannel();

    /// <summary>
    /// Updates both <c>UpdateChannel</c> and <c>UpdateChannelId</c>, triggers <c>OfficeC2RClient.exe</c>,
    /// and verifies the written registry values by re-reading them.
    /// </summary>
    Task<OperationResult> SetAsync(ChannelRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Triggers an in-place Click-to-Run update for the currently installed Office build.
    /// </summary>
    Task<OperationResult> UpdateAsync(UpdateRequest request, CancellationToken cancellationToken = default);
}
