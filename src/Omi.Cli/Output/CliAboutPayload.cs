namespace Omi.Cli.Output;

/// <summary>
/// Trim-safe JSON DTO representing <c>omi-cli about --json</c> output.
/// </summary>
public sealed record CliAboutPayload(
    string Name,
    string Version,
    string Author,
    string Website,
    string License);
