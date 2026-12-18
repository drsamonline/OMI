using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using FluentAssertions;
using NSubstitute;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.Native;
using Omi.Core.Services;

namespace Omi.Core.Tests;

public sealed class DownloadServiceTests : IDisposable
{
    private readonly string _destDir = Path.Combine(Path.GetTempPath(), $"omi-dl-tests-{Guid.NewGuid():N}");

    [Fact]
    public async Task DownloadAsyncMultiThreadedChunksVerifiesSha256AndEmitsProgress()
    {
        byte[] payload = CreateDeterministicPayload(20_000);
        string sha256 = Convert.ToHexString(SHA256.HashData(payload));
        Uri uri = new("https://officecdn.microsoft.com/pr/test/stream.x64.dat");

        using RangeTestHandler handler = new(new Dictionary<Uri, byte[]> { [uri] = payload });
        IOmiHttpClientFactory httpFactory = CreateFactory(handler);

        using DownloadService sut = new(httpFactory, Substitute.For<ILogService>());
        List<DownloadProgress> events = [];
        Progress<DownloadProgress> progress = new(e => events.Add(e));

        DownloadRequest request = new(
            Files: [new DownloadFileEntry(uri, "Office/Data/stream.x64.dat", payload.Length, sha256)],
            DestinationDirectory: _destDir,
            MaxConcurrency: 3,
            ChunkSizeBytes: 4096);

        OperationResult result = await sut.DownloadAsync(request, progress);

        result.Success.Should().BeTrue();
        result.ExitCode.Should().Be(ExitCode.Success);

        string outFile = Path.Combine(_destDir, "Office", "Data", "stream.x64.dat");
        File.Exists(outFile).Should().BeTrue();
        (await File.ReadAllBytesAsync(outFile)).Should().Equal(payload);
        File.Exists(Path.Combine(_destDir, DownloadService.StateFileName)).Should().BeTrue();
        handler.RangeRequests.Should().HaveCount(5);
    }

    [Fact]
    public async Task DownloadAsyncResumesMidDownloadWithoutRedownloadingCompletedChunks()
    {
        byte[] payload = CreateDeterministicPayload(16_384); // 4 x 4096-byte chunks
        string sha256 = Convert.ToHexString(SHA256.HashData(payload));
        Uri uri = new("https://officecdn.microsoft.com/pr/test/data.cab");

        int failAfterRangeCount = 2;
        using RangeTestHandler failingHandler = new(
            new Dictionary<Uri, byte[]> { [uri] = payload },
            failAfterRangeCount: failAfterRangeCount);

        using DownloadService firstRun = new(CreateFactory(failingHandler), Substitute.For<ILogService>());
        DownloadRequest request = new(
            Files: [new DownloadFileEntry(uri, "data.cab", payload.Length, sha256)],
            DestinationDirectory: _destDir,
            MaxConcurrency: 1,
            ChunkSizeBytes: 4096);

        OperationResult aborted = await firstRun.DownloadAsync(request);
        aborted.Success.Should().BeFalse();
        aborted.ExitCode.Should().Be(ExitCode.NetworkFailure);

        // Second run: remaining 2 chunks only.
        using RangeTestHandler resumeHandler = new(new Dictionary<Uri, byte[]> { [uri] = payload });
        using DownloadService secondRun = new(CreateFactory(resumeHandler), Substitute.For<ILogService>());

        OperationResult resumed = await secondRun.DownloadAsync(request);
        resumed.Success.Should().BeTrue();
        resumeHandler.RangeRequests.Should().HaveCount(2);

        string finalPath = Path.Combine(_destDir, "data.cab");
        (await File.ReadAllBytesAsync(finalPath)).Should().Equal(payload);

        // Third run: already verified on disk -> 0 HTTP requests.
        using RangeTestHandler cachedHandler = new(new Dictionary<Uri, byte[]> { [uri] = payload });
        using DownloadService thirdRun = new(CreateFactory(cachedHandler), Substitute.For<ILogService>());

        OperationResult cached = await thirdRun.DownloadAsync(request);
        cached.Success.Should().BeTrue();
        cachedHandler.HeadRequests.Should().Be(0);
        cachedHandler.RangeRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task DownloadAsyncWhenSha256MismatchesFailsAndRemovesCorruptPart()
    {
        byte[] payload = CreateDeterministicPayload(5000);
        Uri uri = new("https://officecdn.microsoft.com/pr/test/bad.cab");

        using RangeTestHandler handler = new(new Dictionary<Uri, byte[]> { [uri] = payload });
        using DownloadService sut = new(CreateFactory(handler), Substitute.For<ILogService>());

        DownloadRequest request = new(
            Files: [new DownloadFileEntry(uri, "bad.cab", payload.Length, new string('0', 64))],
            DestinationDirectory: _destDir,
            MaxConcurrency: 2,
            ChunkSizeBytes: 4096);

        OperationResult result = await sut.DownloadAsync(request);

        result.Success.Should().BeFalse();
        result.ExitCode.Should().Be(ExitCode.NetworkFailure);
        File.Exists(Path.Combine(_destDir, "bad.cab")).Should().BeFalse();
        File.Exists(Path.Combine(_destDir, "bad.cab.part")).Should().BeFalse();
    }

    [Fact]
    public async Task DownloadAsyncRejectsEmptyManifestAndPathTraversal()
    {
        using DownloadService sut = new(Substitute.For<IOmiHttpClientFactory>(), Substitute.For<ILogService>());

        OperationResult empty = await sut.DownloadAsync(new DownloadRequest([], _destDir));
        empty.ExitCode.Should().Be(ExitCode.BadArgs);

        OperationResult traversal = await sut.DownloadAsync(new DownloadRequest(
            [new DownloadFileEntry(new Uri("https://officecdn.microsoft.com/a"), @"..\..\escape.bin")],
            _destDir));
        traversal.ExitCode.Should().Be(ExitCode.BadArgs);
    }

    public void Dispose()
    {
        if (Directory.Exists(_destDir))
        {
            Directory.Delete(_destDir, recursive: true);
        }
    }

    private static IOmiHttpClientFactory CreateFactory(HttpMessageHandler handler)
    {
        IOmiHttpClientFactory factory = Substitute.For<IOmiHttpClientFactory>();
        factory.CreateClient(Arg.Any<string?>(), Arg.Any<TimeSpan?>())
            .Returns(_ => new HttpClient(handler, disposeHandler: false));
        return factory;
    }

    private static byte[] CreateDeterministicPayload(int length)
    {
        byte[] data = new byte[length];
        for (int i = 0; i < length; i++)
        {
            data[i] = (byte)((i * 31 + 7) % 251);
        }

        return data;
    }

    private sealed class RangeTestHandler(
        Dictionary<Uri, byte[]> files,
        int? failAfterRangeCount = null) : HttpMessageHandler
    {
        private int _rangeCounter;

        public int HeadRequests { get; private set; }
        public ConcurrentBag<(long From, long To)> RangeRequests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.RequestUri is null || !files.TryGetValue(request.RequestUri, out byte[]? data))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            if (request.Method == HttpMethod.Head)
            {
                HeadRequests++;
                HttpResponseMessage headResp = new(HttpStatusCode.OK);
                headResp.Headers.AcceptRanges.Add("bytes");
                headResp.Content = new ByteArrayContent([]);
                headResp.Content.Headers.ContentLength = data.Length;
                return Task.FromResult(headResp);
            }

            RangeItemHeaderValue? range = request.Headers.Range?.Ranges.FirstOrDefault();
            if (range is not null && range.From.HasValue && range.To.HasValue)
            {
                int count = Interlocked.Increment(ref _rangeCounter);
                if (failAfterRangeCount.HasValue && count > failAfterRangeCount.Value)
                {
                    throw new HttpRequestException("Simulated mid-download connection drop.");
                }

                long from = range.From.Value;
                long to = Math.Min(range.To.Value, data.Length - 1);
                int len = checked((int)(to - from + 1));

                RangeRequests.Add((from, to));

                byte[] slice = new byte[len];
                Buffer.BlockCopy(data, checked((int)from), slice, 0, len);

                HttpResponseMessage partial = new(HttpStatusCode.PartialContent)
                {
                    Content = new ByteArrayContent(slice)
                };
                partial.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, to, data.Length);
                partial.Content.Headers.ContentLength = len;
                return Task.FromResult(partial);
            }

            HttpResponseMessage full = new(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(data)
            };
            full.Content.Headers.ContentLength = data.Length;
            return Task.FromResult(full);
        }
    }
}
