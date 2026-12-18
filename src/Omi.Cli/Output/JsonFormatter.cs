using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Omi.Core.Configuration;
using Omi.Core.Models;
using Omi.Core.Services;
using Omi.Core.StateMachine;

namespace Omi.Cli.Output;

/// <summary>
/// Trim-safe formatter emitting JSON / NDJSON payloads using source-generated <see cref="CliJsonContext"/>.
/// </summary>
public static class JsonFormatter
{
    /// <summary>
    /// Serializes an <see cref="OperationResult"/> payload.
    /// </summary>
    public static string FormatResult(OperationResult result, bool indented = false)
    {
        ArgumentNullException.ThrowIfNull(result);
        CliResultPayload payload = new(
            Success: result.Success,
            ExitCode: (int)result.ExitCode,
            ExitCodeName: result.ExitCode.ToString(),
            Message: result.Message,
            Details: result.Details);

        JsonTypeInfo<CliResultPayload> typeInfo = indented
            ? CliIndentedJsonContext.Default.CliResultPayload
            : CliJsonContext.Default.CliResultPayload;

        return JsonSerializer.Serialize(payload, typeInfo);
    }

    /// <summary>
    /// Serializes a <see cref="ProgressEvent"/> as a single-line NDJSON record matching <c>plan.md §7.4</c>.
    /// </summary>
    public static string FormatProgressEvent(ProgressEvent progressEvent)
    {
        ArgumentNullException.ThrowIfNull(progressEvent);
        return JsonSerializer.Serialize(progressEvent, CliJsonContext.Default.ProgressEvent);
    }

    /// <summary>
    /// Serializes <c>omi-cli about --json</c> attribution payload.
    /// </summary>
    public static string FormatAbout(CliAboutPayload about)
    {
        ArgumentNullException.ThrowIfNull(about);
        return JsonSerializer.Serialize(about, CliIndentedJsonContext.Default.CliAboutPayload);
    }

    /// <summary>Serializes the product catalog.</summary>
    public static string FormatProducts(IReadOnlyList<ProductInfo> products) =>
        JsonSerializer.Serialize(products, CliIndentedJsonContext.Default.IReadOnlyListProductInfo);

    /// <summary>Serializes the channel catalog.</summary>
    public static string FormatChannels(IReadOnlyList<ChannelInfo> channels) =>
        JsonSerializer.Serialize(channels, CliIndentedJsonContext.Default.IReadOnlyListChannelInfo);

    /// <summary>Serializes <c>ExcludeApp</c> IDs.</summary>
    public static string FormatStrings(IReadOnlyList<string> values) =>
        JsonSerializer.Serialize(values, CliIndentedJsonContext.Default.IReadOnlyListString);

    /// <summary>Serializes preset definitions.</summary>
    public static string FormatPresets(IReadOnlyList<PresetInfo> presets) =>
        JsonSerializer.Serialize(presets, CliIndentedJsonContext.Default.IReadOnlyListPresetInfo);
}
