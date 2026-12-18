namespace Omi.Core.StateMachine;

/// <summary>
/// Persists and reloads <see cref="OperationContext"/> checkpoints for crash/restart recovery.
/// </summary>
public interface ICheckpointStore
{
    /// <summary>Atomically writes <paramref name="context"/> to persistent storage.</summary>
    Task SaveAsync(OperationContext context, CancellationToken cancellationToken = default);

    /// <summary>Loads an existing checkpoint by <paramref name="operationId"/>, or returns <see langword="null"/>.</summary>
    Task<OperationContext?> LoadAsync(string operationId, CancellationToken cancellationToken = default);

    /// <summary>Deletes a checkpoint file if it exists.</summary>
    Task DeleteAsync(string operationId, CancellationToken cancellationToken = default);

    /// <summary>Lists all persisted operation checkpoints.</summary>
    Task<IReadOnlyList<OperationContext>> ListAsync(CancellationToken cancellationToken = default);
}
