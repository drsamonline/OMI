using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.Native;
using Omi.Core.Serialization;

namespace Omi.Core.Services;

/// <summary>
/// Multi-threaded, resumable HTTP Range downloader with atomic chunk-map persistence and SHA-256 verification.
/// </summary>
public sealed class DownloadService : IDownloadService, IDisposable
{
    /// <summary>File name of the persisted chunk-resume state inside the cache directory.</summary>
    public const string StateFileName = ".omi-download-state.json";

    private readonly IOmiHttpClientFactory _httpClientFactory;
    private readonly ILogService _log;
    private readonly SemaphoreSlim _stateLock = new(1, 1);

    /// <summary>
    /// Initializes a new <see cref="DownloadService"/>.
    /// </summary>
    public DownloadService(IOmiHttpClientFactory httpClientFactory, ILogService log)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(log);

        _httpClientFactory = httpClientFactory;
        _log = log;
    }

    /// <inheritdoc />
    public async Task<OperationResult> DownloadAsync(
        DownloadRequest request,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Files.Count == 0)
        {
            return OperationResult.Fail(ExitCode.BadArgs, "Download manifest contains no files.");
        }

        if (string.IsNullOrWhiteSpace(request.DestinationDirectory))
        {
            return OperationResult.Fail(ExitCode.BadArgs, "Destination directory cannot be empty.");
        }

        int concurrency = Math.Max(1, request.MaxConcurrency);
        int chunkSize = Math.Max(4096, request.ChunkSizeBytes);
        string destRoot = Path.GetFullPath(request.DestinationDirectory.Trim());
        Directory.CreateDirectory(destRoot);

        string? effectiveProxy = OmiHttpClientFactory.ResolveProxyUrl(request.ProxyUrl);
        string statePath = Path.Combine(destRoot, StateFileName);
        DownloadChunkMap chunkMap = await LoadChunkMapAsync(statePath, cancellationToken).ConfigureAwait(false);

        using HttpClient client = _httpClientFactory.CreateClient(
            effectiveProxy,
            request.Timeout ?? TimeSpan.FromMinutes(10));

        long totalKnownBytes = request.Files.Sum(f => Math.Max(0, f.ExpectedSize ?? 0));
        long completedBytes = 0;
        int completedFiles = 0;

        try
        {
            foreach (DownloadFileEntry entry in request.Files)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string finalPath = OmiPaths.ResolveContainedPath(destRoot, entry.RelativePath, nameof(request));
                string key = NormalizeRelativeKey(entry.RelativePath);

                if (await IsAlreadyCompleteAsync(entry, finalPath, key, chunkMap, cancellationToken).ConfigureAwait(false))
                {
                    long existingLen = new FileInfo(finalPath).Length;
                    completedBytes += existingLen;
                    if (totalKnownBytes == 0)
                    {
                        totalKnownBytes += existingLen;
                    }

                    completedFiles++;
                    progress?.Report(new DownloadProgress(
                        key,
                        completedBytes,
                        Math.Max(completedBytes, totalKnownBytes),
                        completedFiles,
                        request.Files.Count,
                        $"Verified cached {key}"));
                    continue;
                }

                (long length, bool supportsRanges) = await ProbeFileAsync(client, entry, cancellationToken)
                    .ConfigureAwait(false);

                if (totalKnownBytes == 0 && length > 0)
                {
                    totalKnownBytes += length;
                }

                string partPath = finalPath + ".part";
                string? parentDir = Path.GetDirectoryName(finalPath);
                if (!string.IsNullOrWhiteSpace(parentDir))
                {
                    Directory.CreateDirectory(parentDir);
                }

                if (length > 0 && supportsRanges)
                {
                    long fileBytesDone = await DownloadChunkedAsync(
                        client,
                        entry,
                        key,
                        partPath,
                        length,
                        chunkSize,
                        concurrency,
                        chunkMap,
                        statePath,
                        delta =>
                        {
                            long current = Interlocked.Add(ref completedBytes, delta);
                            progress?.Report(new DownloadProgress(
                                key,
                                current,
                                Math.Max(current, totalKnownBytes),
                                completedFiles,
                                request.Files.Count,
                                $"Downloading {key}"));
                        },
                        cancellationToken).ConfigureAwait(false);

                    // Ensure completedBytes reflects exact size even on resume.
                    _ = fileBytesDone;
                }
                else
                {
                    long streamed = await DownloadSingleStreamAsync(
                        client,
                        entry,
                        partPath,
                        cancellationToken).ConfigureAwait(false);
                    Interlocked.Add(ref completedBytes, streamed);
                }

                bool checksumValid = await VerifyFileAsync(partPath, entry, cancellationToken).ConfigureAwait(false);
                if (!checksumValid)
                {
                    OmiPaths.TryDeleteFile(partPath);
                    await UpdateFileStateAsync(chunkMap, statePath, key, state =>
                    {
                        state.Verified = false;
                        state.CompletedChunks.Clear();
                    }, cancellationToken).ConfigureAwait(false);

                    string hashError = $"SHA-256 or size verification failed for '{key}'.";
                    _log.LogError(hashError);
                    return OperationResult.Fail(ExitCode.NetworkFailure, hashError);
                }

                File.Move(partPath, finalPath, overwrite: true);
                long verifiedLength = new FileInfo(finalPath).Length;

                await UpdateFileStateAsync(chunkMap, statePath, key, state =>
                {
                    state.TotalBytes = verifiedLength;
                    state.ChunkSizeBytes = chunkSize;
                    state.Verified = true;
                }, cancellationToken).ConfigureAwait(false);

                completedFiles++;
                progress?.Report(new DownloadProgress(
                    key,
                    completedBytes,
                    Math.Max(completedBytes, totalKnownBytes),
                    completedFiles,
                    request.Files.Count,
                    $"Completed {key}"));
            }

            _log.LogInfo($"Downloaded and verified {completedFiles} file(s) into '{destRoot}'.");
            return OperationResult.Ok(
                $"Downloaded and verified {completedFiles} file(s).",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["DestinationDirectory"] = destRoot,
                    ["CompletedFiles"] = completedFiles.ToString(CultureInfo.InvariantCulture),
                    ["BytesDone"] = completedBytes.ToString(CultureInfo.InvariantCulture)
                });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (ArgumentException ex)
        {
            _log.LogError($"Invalid download path: {ex.Message}");
            return OperationResult.Fail(ExitCode.BadArgs, ex.Message);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            string msg = $"Download failed: {ex.Message}";
            _log.LogError(msg);
            return OperationResult.Fail(ExitCode.NetworkFailure, msg);
        }
    }

    private async Task<long> DownloadChunkedAsync(
        HttpClient client,
        DownloadFileEntry entry,
        string key,
        string partPath,
        long totalLength,
        int chunkSize,
        int concurrency,
        DownloadChunkMap chunkMap,
        string statePath,
        Action<long> onChunkBytes,
        CancellationToken cancellationToken)
    {
        int chunkCount = checked((int)((totalLength + chunkSize - 1) / chunkSize));
        HashSet<int> alreadyDone;

        DownloadFileState fileState = await GetOrResetFileStateAsync(
            chunkMap,
            statePath,
            key,
            partPath,
            totalLength,
            chunkSize,
            cancellationToken).ConfigureAwait(false);

        alreadyDone = new HashSet<int>(fileState.CompletedChunks);

        long preCompletedBytes = 0;
        foreach (int index in alreadyDone)
        {
            if (index >= 0 && index < chunkCount)
            {
                preCompletedBytes += GetChunkLength(index, totalLength, chunkSize);
            }
        }

        if (preCompletedBytes > 0)
        {
            onChunkBytes(preCompletedBytes);
        }

        List<int> pendingChunks = Enumerable.Range(0, chunkCount)
            .Where(i => !alreadyDone.Contains(i))
            .ToList();

        if (pendingChunks.Count == 0)
        {
            return totalLength;
        }

        using SafeFileHandle handle = File.OpenHandle(
            partPath,
            FileMode.OpenOrCreate,
            FileAccess.Write,
            FileShare.ReadWrite,
            FileOptions.Asynchronous | FileOptions.RandomAccess);

        RandomAccess.SetLength(handle, totalLength);

        using SemaphoreSlim gate = new(concurrency, concurrency);
        List<Task> tasks = [];

        foreach (int chunkIndex in pendingChunks)
        {
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    long offset = (long)chunkIndex * chunkSize;
                    int len = GetChunkLength(chunkIndex, totalLength, chunkSize);
                    long end = offset + len - 1;

                    using HttpRequestMessage req = new(HttpMethod.Get, entry.SourceUri);
                    req.Headers.Range = new RangeHeaderValue(offset, end);

                    using HttpResponseMessage resp = await client.SendAsync(
                        req,
                        HttpCompletionOption.ResponseContentRead,
                        cancellationToken).ConfigureAwait(false);

                    if (resp.StatusCode != HttpStatusCode.PartialContent && resp.StatusCode != HttpStatusCode.OK)
                    {
                        throw new HttpRequestException(
                            $"Unexpected HTTP status {(int)resp.StatusCode} for chunk {chunkIndex} of '{key}'.");
                    }

                    byte[] bytes = await resp.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                    if (resp.StatusCode == HttpStatusCode.OK && bytes.Length == totalLength)
                    {
                        byte[] slice = new byte[len];
                        Buffer.BlockCopy(bytes, checked((int)offset), slice, 0, len);
                        bytes = slice;
                    }
                    else if (bytes.Length != len)
                    {
                        throw new IOException(
                            $"Chunk {chunkIndex} length mismatch for '{key}': expected {len}, got {bytes.Length}.");
                    }

                    await RandomAccess.WriteAsync(handle, bytes, offset, cancellationToken).ConfigureAwait(false);

                    await UpdateFileStateAsync(chunkMap, statePath, key, state =>
                    {
                        if (!state.CompletedChunks.Contains(chunkIndex))
                        {
                            state.CompletedChunks.Add(chunkIndex);
                            state.CompletedChunks.Sort();
                        }
                    }, cancellationToken).ConfigureAwait(false);

                    onChunkBytes(len);
                }
                finally
                {
                    gate.Release();
                }
            }, cancellationToken));
        }

        await Task.WhenAll(tasks).ConfigureAwait(false);
        return totalLength;
    }

    private static async Task<long> DownloadSingleStreamAsync(
        HttpClient client,
        DownloadFileEntry entry,
        string partPath,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await client.GetAsync(
            entry.SourceUri,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken).ConfigureAwait(false);

        response.EnsureSuccessStatusCode();

        await using FileStream fs = new(partPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await response.Content.CopyToAsync(fs, cancellationToken).ConfigureAwait(false);
        return fs.Length;
    }

    private static async Task<(long Length, bool SupportsRanges)> ProbeFileAsync(
        HttpClient client,
        DownloadFileEntry entry,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpRequestMessage head = new(HttpMethod.Head, entry.SourceUri);
            using HttpResponseMessage resp = await client.SendAsync(
                head,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);

            if (resp.IsSuccessStatusCode)
            {
                long len = resp.Content.Headers.ContentLength ?? entry.ExpectedSize ?? -1;
                bool ranges = resp.Headers.AcceptRanges.Contains("bytes", StringComparer.OrdinalIgnoreCase);
                return (len, ranges);
            }
        }
        catch (HttpRequestException)
        {
            // Fall back to manifest length or single-stream GET below.
        }

        return (entry.ExpectedSize ?? -1, false);
    }

    private static async Task<bool> IsAlreadyCompleteAsync(
        DownloadFileEntry entry,
        string finalPath,
        string key,
        DownloadChunkMap chunkMap,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(finalPath))
        {
            return false;
        }

        if (!chunkMap.Files.TryGetValue(key, out DownloadFileState? state) || !state.Verified)
        {
            return false;
        }

        return await VerifyFileAsync(finalPath, entry, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<bool> VerifyFileAsync(
        string filePath,
        DownloadFileEntry entry,
        CancellationToken cancellationToken)
    {
        FileInfo info = new(filePath);
        if (!info.Exists)
        {
            return false;
        }

        if (entry.ExpectedSize.HasValue && info.Length != entry.ExpectedSize.Value)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(entry.ExpectedSha256))
        {
            return true;
        }

        await using FileStream stream = new(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        byte[] hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        string actualHex = Convert.ToHexString(hash);
        return string.Equals(actualHex, entry.ExpectedSha256.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private async Task<DownloadFileState> GetOrResetFileStateAsync(
        DownloadChunkMap chunkMap,
        string statePath,
        string key,
        string partPath,
        long totalLength,
        int chunkSize,
        CancellationToken cancellationToken)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!chunkMap.Files.TryGetValue(key, out DownloadFileState? state)
                || state.TotalBytes != totalLength
                || state.ChunkSizeBytes != chunkSize
                || !File.Exists(partPath))
            {
                state = new DownloadFileState
                {
                    RelativePath = key,
                    TotalBytes = totalLength,
                    ChunkSizeBytes = chunkSize,
                    CompletedChunks = [],
                    Verified = false
                };
                chunkMap.Files[key] = state;
                await PersistChunkMapCoreAsync(chunkMap, statePath, cancellationToken).ConfigureAwait(false);
            }

            return state;
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private async Task UpdateFileStateAsync(
        DownloadChunkMap chunkMap,
        string statePath,
        string key,
        Action<DownloadFileState> mutate,
        CancellationToken cancellationToken)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!chunkMap.Files.TryGetValue(key, out DownloadFileState? state))
            {
                state = new DownloadFileState { RelativePath = key };
                chunkMap.Files[key] = state;
            }

            mutate(state);
            await PersistChunkMapCoreAsync(chunkMap, statePath, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private static async Task<DownloadChunkMap> LoadChunkMapAsync(string statePath, CancellationToken cancellationToken)
    {
        if (!File.Exists(statePath))
        {
            return new DownloadChunkMap();
        }

        try
        {
            await using FileStream fs = new(statePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            DownloadChunkMap? loaded = await JsonSerializer.DeserializeAsync(
                fs,
                OmiJsonContext.Default.DownloadChunkMap,
                cancellationToken).ConfigureAwait(false);
            return loaded ?? new DownloadChunkMap();
        }
        catch (JsonException)
        {
            return new DownloadChunkMap();
        }
    }

    private static Task PersistChunkMapCoreAsync(
        DownloadChunkMap chunkMap,
        string statePath,
        CancellationToken cancellationToken)
    {
        chunkMap.UpdatedUtc = DateTimeOffset.UtcNow;
        return OmiPaths.WriteAtomicJsonAsync(statePath, chunkMap, OmiJsonContext.Default.DownloadChunkMap, cancellationToken);
    }

    private static int GetChunkLength(int chunkIndex, long totalLength, int chunkSize)
    {
        long offset = (long)chunkIndex * chunkSize;
        long remaining = totalLength - offset;
        return checked((int)Math.Min(chunkSize, remaining));
    }

    private static string NormalizeRelativeKey(string relativePath)
    {
        return relativePath.Trim().Replace('\\', '/');
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _stateLock.Dispose();
    }
}
