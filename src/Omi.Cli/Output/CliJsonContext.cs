using System.Text.Json.Serialization;
using Omi.Core.Configuration;
using Omi.Core.Services;
using Omi.Core.StateMachine;

namespace Omi.Cli.Output;

/// <summary>
/// Compact source-generated JSON serialization context for <c>Omi.Cli</c>.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(CliResultPayload))]
[JsonSerializable(typeof(CliAboutPayload))]
[JsonSerializable(typeof(ProgressEvent))]
[JsonSerializable(typeof(IReadOnlyList<ProductInfo>))]
[JsonSerializable(typeof(IReadOnlyList<ChannelInfo>))]
[JsonSerializable(typeof(IReadOnlyList<string>))]
[JsonSerializable(typeof(IReadOnlyList<PresetInfo>))]
internal sealed partial class CliJsonContext : JsonSerializerContext
{
}
