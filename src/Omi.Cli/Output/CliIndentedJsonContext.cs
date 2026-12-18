using System.Text.Json.Serialization;
using Omi.Core.Configuration;
using Omi.Core.Services;
using Omi.Core.StateMachine;

namespace Omi.Cli.Output;

/// <summary>
/// Indented source-generated JSON serialization context for human/script inspection commands.
/// </summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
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
internal sealed partial class CliIndentedJsonContext : JsonSerializerContext
{
}
