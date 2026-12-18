using System.Net;

namespace Omi.Core.Native;

/// <summary>
/// Default <see cref="IOmiHttpClientFactory"/> supporting explicit proxy URLs and environment proxies.
/// </summary>
public sealed class OmiHttpClientFactory : IOmiHttpClientFactory
{
    /// <summary>
    /// Resolves an explicit proxy URL or falls back to <c>HTTPS_PROXY</c> / <c>https_proxy</c>.
    /// </summary>
    public static string? ResolveProxyUrl(string? explicitProxy, IEnvironmentProbe? probe = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitProxy))
        {
            return explicitProxy.Trim();
        }

        string? httpsProxy = probe is not null
            ? probe.GetEnvironmentVariable("HTTPS_PROXY")
            : Environment.GetEnvironmentVariable("HTTPS_PROXY");
        if (!string.IsNullOrWhiteSpace(httpsProxy))
        {
            return httpsProxy.Trim();
        }

        string? lowerProxy = probe is not null
            ? probe.GetEnvironmentVariable("https_proxy")
            : Environment.GetEnvironmentVariable("https_proxy");
        return string.IsNullOrWhiteSpace(lowerProxy) ? null : lowerProxy.Trim();
    }

    /// <inheritdoc />
    public HttpClient CreateClient(string? proxyUrl = null, TimeSpan? timeout = null)
    {
        HttpClientHandler handler = new()
        {
            AllowAutoRedirect = true,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };

        if (!string.IsNullOrWhiteSpace(proxyUrl))
        {
            handler.Proxy = new WebProxy(proxyUrl.Trim());
            handler.UseProxy = true;
        }

        HttpClient client = new(handler, disposeHandler: true);
        if (timeout.HasValue)
        {
            client.Timeout = timeout.Value;
        }

        return client;
    }
}
