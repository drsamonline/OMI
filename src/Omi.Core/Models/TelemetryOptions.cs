namespace Omi.Core.Models;

/// <summary>
/// Options controlling <see cref="Services.ITelemetryService.ApplyAsync"/> and <c>RevertAsync</c>
/// per <c>plan.md §5.5</c> and <c>§9</c>.
/// </summary>
public sealed record TelemetryOptions(
    TelemetryScope Scope = TelemetryScope.Both,
    bool DeleteTasks = false,
    bool HostsBlock = false,
    bool Reapply = false,
    bool? ManageScheduledTasks = null);
