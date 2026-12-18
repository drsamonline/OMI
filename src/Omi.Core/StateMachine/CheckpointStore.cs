using System.Text.Json;
using Omi.Core.Native;
using Omi.Core.Serialization;

namespace Omi.Core.StateMachine;

/// <summary>
/// JSON checkpoint persistence under <c>%LOCALAPPDATA%\OMI\state\&lt;opid&gt;.json</c> using atomic temp-file replacement.
/// </summary>
public sealed class CheckpointStore : ICheckpointStore
{
    private readonly string _stateDirectory;

    /// <summary>
    /// Initializes a new <see cref="CheckpointStore"/>.
    /// </summary>
    /// <param name="stateDirectory">Optional override directory; defaults to <c>%LOCALAPPDATA%\OMI\state</c>.</param>
    public CheckpointStore(string? stateDirectory = null)
    {
        _stateDirectory = string.IsNullOrWhiteSpace(stateDirectory)
            ? GetDefaultStateDirectory()
            : Path.GetFullPath(stateDirectory.Trim());
    }

    /// <summary>
    /// Returns the default OMI state directory (<c>%LOCALAPPDATA%\OMI\state</c>).
    /// </summary>
    public static string GetDefaultStateDirectory() => OmiPaths.GetLocalAppDataDirectory("state");

    /// <inheritdoc />
    public async Task SaveAsync(OperationContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        string path = GetSafeCheckpointPath(context.OperationId);

        Directory.CreateDirectory(_stateDirectory);
        context.UpdatedUtc = DateTimeOffset.UtcNow;

        await OmiPaths.WriteAtomicJsonAsync(path, context, OmiJsonContext.Default.OperationContext, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<OperationContext?> LoadAsync(string operationId, CancellationToken cancellationToken = default)
    {
        string path = GetSafeCheckpointPath(operationId);
        if (!File.Exists(path))
        {
            return null;
        }

        await using FileStream fs = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return await JsonSerializer.DeserializeAsync(fs, OmiJsonContext.Default.OperationContext, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task DeleteAsync(string operationId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string path = GetSafeCheckpointPath(operationId);
        OmiPaths.TryDeleteFile(path);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OperationContext>> ListAsync(CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_stateDirectory))
        {
            return [];
        }

        List<OperationContext> items = [];
        foreach (string file in Directory.EnumerateFiles(_stateDirectory, "*.json", SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await using FileStream fs = new(file, FileMode.Open, FileAccess.Read, FileShare.Read);
                OperationContext? loaded = await JsonSerializer.DeserializeAsync(
                    fs,
                    OmiJsonContext.Default.OperationContext,
                    cancellationToken).ConfigureAwait(false);
                if (loaded is not null)
                {
                    items.Add(loaded);
                }
            }
            catch (JsonException)
            {
                // Ignore corrupt/incomplete files during listing.
            }
        }

        return items;
    }

    private string GetSafeCheckpointPath(string operationId)
    {
        if (string.IsNullOrWhiteSpace(operationId))
        {
            throw new ArgumentException("Operation ID cannot be null or whitespace.", nameof(operationId));
        }

        string safeId = OmiPaths.SanitizeFileNameSegment(operationId, replaceDotsAndSlashes: true, lowercase: false);
        if (string.IsNullOrWhiteSpace(safeId))
        {
            throw new ArgumentException("Operation ID contains no valid characters.", nameof(operationId));
        }

        return OmiPaths.ResolveContainedPath(_stateDirectory, $"{safeId}.json", nameof(operationId));
    }
}
