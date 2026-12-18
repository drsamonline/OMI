namespace Omi.Core.Native;

/// <summary>
/// Creates proxy-configured <see cref="HttpClient"/> instances for ODT fetch, pre-flight, and chunked downloads.
/// </summary>
public interface IOmiHttpClientFactory
{
    /// <summary>
    /// Creates an <see cref="HttpClient"/> configured with <paramref name="proxyUrl"/> (if provided) and <paramref name="timeout"/>.
    /// </summary>
    HttpClient CreateClient(string? proxyUrl = null, TimeSpan? timeout = null);
}
