using System.Text.Json.Serialization;
using Omi.Core.Configuration;
using Omi.Core.Models;
using Omi.Core.StateMachine;

namespace Omi.Core.Serialization;

/// <summary>
/// Source-generated, trim-safe JSON serialization context for <c>Omi.Core</c> persistence models.
/// </summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(OperationContext))]
[JsonSerializable(typeof(ConfigurationModel))]
[JsonSerializable(typeof(DownloadChunkMap))]
internal sealed partial class OmiJsonContext : JsonSerializerContext
{
}
