using System.Text.Json.Serialization;

namespace Omi.Core.StateMachine;

/// <summary>
/// Structured progress notification emitted at each state transition and download chunk,
/// matching the NDJSON contract in <c>plan.md §7.4</c>.
/// </summary>
public sealed record ProgressEvent(
    [property: JsonPropertyName("ts")] DateTimeOffset Ts,
    [property: JsonPropertyName("op")] string Op,
    [property: JsonPropertyName("step")] string Step,
    [property: JsonPropertyName("subStep")] string SubStep,
    [property: JsonPropertyName("percent")] int Percent,
    [property: JsonPropertyName("bytesDone")] long BytesDone,
    [property: JsonPropertyName("bytesTotal")] long BytesTotal,
    [property: JsonPropertyName("message")] string Message)
{
    /// <summary>
    /// Creates a <see cref="ProgressEvent"/> stamped with <see cref="DateTimeOffset.UtcNow"/>.
    /// </summary>
    public static ProgressEvent Create(
        string op,
        OperationState step,
        int percent,
        string message,
        long bytesDone = 0,
        long bytesTotal = 0,
        string subStep = "")
    {
        return new ProgressEvent(
            Ts: DateTimeOffset.UtcNow,
            Op: op,
            Step: step.ToString().ToLowerInvariant(),
            SubStep: subStep,
            Percent: Math.Clamp(percent, 0, 100),
            BytesDone: Math.Max(0, bytesDone),
            BytesTotal: Math.Max(0, bytesTotal),
            Message: message);
    }
}
