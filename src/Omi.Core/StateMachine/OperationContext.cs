namespace Omi.Core.StateMachine;

/// <summary>
/// Persisted checkpoint state for a resumable OMI operation.
/// </summary>
public sealed class OperationContext
{
    /// <summary>Unique identifier for this operation (used as the checkpoint filename).</summary>
    public string OperationId { get; set; } = string.Empty;

    /// <summary>Operation kind (<c>install</c>, <c>download</c>, <c>modify</c>).</summary>
    public string OperationType { get; set; } = "install";

    /// <summary>Current or last-entered workflow state.</summary>
    public OperationState State { get; set; } = OperationState.Pending;

    /// <summary>Ordered list of states that completed successfully.</summary>
    public List<OperationState> CompletedSteps { get; set; } = [];

    /// <summary>Serialized target ODT <c>configuration.xml</c> generated during <see cref="OperationState.Plan"/>.</summary>
    public string? PlannedConfigurationXml { get; set; }

    /// <summary>Previous ODT <c>configuration.xml</c> snapshot captured for rollback on modify failures.</summary>
    public string? PreviousConfigurationXml { get; set; }

    /// <summary>Local cache directory associated with this operation, if any.</summary>
    public string? CacheDirectory { get; set; }

    /// <summary>UTC timestamp when the operation started.</summary>
    public DateTimeOffset StartedUtc { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>UTC timestamp of the most recent checkpoint update.</summary>
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Last error message if the operation failed or paused.</summary>
    public string? LastError { get; set; }

    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="step"/> has already completed in a prior run.
    /// </summary>
    public bool IsStepCompleted(OperationState step) => CompletedSteps.Contains(step);

    /// <summary>
    /// Records <paramref name="step"/> as completed without duplicating entries.
    /// </summary>
    public void MarkStepCompleted(OperationState step)
    {
        if (!CompletedSteps.Contains(step))
        {
            CompletedSteps.Add(step);
        }

        State = step;
        UpdatedUtc = DateTimeOffset.UtcNow;
    }
}
