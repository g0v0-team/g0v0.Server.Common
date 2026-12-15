// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Security.Cryptography;
using System.Text;
using g0v0.Server.Common.Database.Models;
using g0v0.Server.Common.Database.Repository;
using g0v0.Server.Common.Screenshots;
using g0v0.Server.Common.Storage;
using NUnit.Framework;
using osu.Framework.Imaging;

namespace g0v0.Server.Common.Tests.Screenshots;

[TestFixture]
public class ScreenshotServiceTests
{
    private const int UserId = 42;
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task UploadAsync_WithJpeg_StoresOriginalBytesAndRecordsUpload()
    {
        byte[] jpeg = CreateJpeg();
        FakeScreenshotRepository repository = new();
        FakeStorageService storage = new();
        ScreenshotService service = new(repository, storage, new FixedTimeProvider(Now));

        string? hash = await service.UploadAsync(UserId, jpeg).ConfigureAwait(false);

        string expectedHash = Convert.ToHexStringLower(SHA256.HashData(jpeg));
        string expectedPath = $"screenshots/{UserId}_{expectedHash}.jpg";
        Assert.Multiple(() =>
        {
            Assert.That(hash, Is.EqualTo(expectedHash));
            Assert.That(storage.Files, Has.Count.EqualTo(1));
            Assert.That(storage.Files.ContainsKey(expectedPath), Is.True);
            Assert.That(storage.Files[expectedPath].Content, Is.EqualTo(jpeg));
            Assert.That(storage.Files[expectedPath].ContentType, Is.EqualTo("image/jpeg"));
            Assert.That(repository.Uploads, Has.Count.EqualTo(1));

            Screenshot recorded = repository.Uploads[0];
            Assert.That(recorded.Sha256Hash, Is.EqualTo(expectedHash));
            Assert.That(recorded.UserId, Is.EqualTo(UserId));
            Assert.That(recorded.Url, Is.EqualTo($"https://storage.test/{expectedPath}"));
            Assert.That(recorded.Timestamp, Is.EqualTo(Now));
            Assert.That(recorded.LastAccess, Is.EqualTo(Now));
        });
    }

    [Test]
    public async Task UploadAsync_WithPng_ConvertsToJpeg()
    {
        byte[] png = CreatePng();
        FakeScreenshotRepository repository = new();
        FakeStorageService storage = new();
        ScreenshotService service = new(repository, storage, new FixedTimeProvider(Now));

        string? hash = await service.UploadAsync(UserId, png).ConfigureAwait(false);

        byte[] stored = storage.Files.Values.Single().Content;
        Assert.Multiple(() =>
        {
            Assert.That(hash, Is.Not.Null);
            Assert.That(stored, Is.Not.EqualTo(png));
            Assert.That(stored[..3], Is.EqualTo(new byte[] { 0xFF, 0xD8, 0xFF }));
            Assert.That(hash, Is.EqualTo(Convert.ToHexStringLower(SHA256.HashData(stored))));
            Assert.That(repository.Uploads, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task UploadAsync_WithPngMetadata_StripsMetadata()
    {
        const string marker = "g0v0-screenshot-metadata-marker";
        byte[] png = AddPngTextChunk(CreatePng(), "Comment", marker);
        FakeScreenshotRepository repository = new();
        FakeStorageService storage = new();
        ScreenshotService service = new(repository, storage, new FixedTimeProvider(Now));

        string? hash = await service.UploadAsync(UserId, png).ConfigureAwait(false);

        byte[] stored = storage.Files.Values.Single().Content;
        Assert.Multiple(() =>
        {
            Assert.That(hash, Is.Not.Null);
            Assert.That(Encoding.ASCII.GetString(stored), Does.Not.Contain(marker));
        });
    }

    [Test]
    public async Task UploadAsync_WithEmptyContent_RejectsUpload()
    {
        await AssertRejectedAsync([]).ConfigureAwait(false);
    }

    [Test]
    public async Task UploadAsync_WithOversizedContent_RejectsUpload()
    {
        await AssertRejectedAsync(new byte[ScreenshotService.MaximumUploadSize + 1]).ConfigureAwait(false);
    }

    [Test]
    public async Task UploadAsync_WithUnsupportedFormat_RejectsUpload()
    {
        await AssertRejectedAsync(CreateBmp()).ConfigureAwait(false);
    }

    [Test]
    public async Task UploadAsync_WithCorruptJpeg_RejectsUpload()
    {
        byte[] jpeg = CreateJpeg();
        await AssertRejectedAsync(jpeg[..(jpeg.Length / 2)]).ConfigureAwait(false);
    }

    [Test]
    public async Task UploadAsync_WithTooManyPixels_RejectsUpload()
    {
        byte[] png = PatchPngDimensions(CreatePng(), 8_000, 5_000);
        await AssertRejectedAsync(png).ConfigureAwait(false);
    }

    [Test]
    public async Task UploadAsync_WithPngWithoutImageData_RejectsUpload()
    {
        byte[] png = CreatePng();
        byte[] headerOnly = [.. png[..33], .. png[^12..]];
        await AssertRejectedAsync(headerOnly).ConfigureAwait(false);
    }

    private static async Task AssertRejectedAsync(byte[] content)
    {
        FakeScreenshotRepository repository = new();
        FakeStorageService storage = new();
        ScreenshotService service = new(repository, storage, new FixedTimeProvider(Now));

        string? hash = await service.UploadAsync(UserId, content).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(hash, Is.Null);
            Assert.That(storage.Files, Is.Empty);
            Assert.That(repository.Uploads, Is.Empty);
        });
    }

    private static byte[] CreateJpeg()
    {
        using MemoryStream output = new();
        using Image<Rgba32> image = CreateImage(64, 64);
        image.SaveAsJpegAsync(output, quality: 90).GetAwaiter().GetResult();
        return output.ToArray();
    }

    private static byte[] CreatePng()
    {
        using MemoryStream output = new();
        using Image<Rgba32> image = CreateImage(8, 8);
        image.SaveAsPng(output);
        return output.ToArray();
    }

    private static byte[] CreateBmp()
    {
        using MemoryStream output = new();
        using Image<Rgba32> image = CreateImage(2, 2);
        image.SaveAsBmp(output);
        return output.ToArray();
    }

    private static Image<Rgba32> CreateImage(int width, int height)
    {
        Image<Rgba32> image = new(width, height);
        for (int i = 0; i < image.Pixels.Length; i++)
        {
            byte value = (byte)((i * 37) % 256);
            image.Pixels[i] = new Rgba32(value, (byte)((value * 3) % 256), (byte)((value * 7) % 256));
        }

        return image;
    }

    private static byte[] PatchPngDimensions(byte[] png, uint width, uint height)
    {
        byte[] patched = (byte[])png.Clone();
        WriteUInt32BigEndian(patched, 16, width);
        WriteUInt32BigEndian(patched, 20, height);
        WriteUInt32BigEndian(patched, 29, ComputeCrc32(patched.AsSpan(12, 17)));
        return patched;
    }

    private static byte[] AddPngTextChunk(byte[] png, string keyword, string text)
    {
        byte[] chunkType = "tEXt"u8.ToArray();
        byte[] data = Encoding.ASCII.GetBytes($"{keyword}\0{text}");
        byte[] crcInput = [.. chunkType, .. data];
        byte[] lengthBytes = new byte[4];
        WriteUInt32BigEndian(lengthBytes, 0, (uint)data.Length);
        byte[] crcBytes = new byte[4];
        WriteUInt32BigEndian(crcBytes, 0, ComputeCrc32(crcInput));

        using MemoryStream output = new();
        int iendOffset = png.Length - 12;
        output.Write(png, 0, iendOffset);
        output.Write(lengthBytes);
        output.Write(chunkType);
        output.Write(data);
        output.Write(crcBytes);
        output.Write(png, iendOffset, 12);
        return output.ToArray();
    }

    private static uint ComputeCrc32(ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte value in data)
        {
            crc ^= value;
            for (int i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }

    private static void WriteUInt32BigEndian(byte[] buffer, int offset, uint value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }

    private sealed class FakeScreenshotRepository : IScreenshotRepository
    {
        public List<Screenshot> Uploads { get; } = [];

        public Task<Screenshot> RecordUploadAsync(Screenshot screenshot, CancellationToken cancellationToken = default)
        {
            Uploads.Add(screenshot);
            return Task.FromResult(screenshot);
        }
    }

    private sealed class FakeStorageService : IStorageService
    {
        public Dictionary<string, StoredFile> Files { get; } = [];

        public Task WriteFileAsync(
            string filePath,
            byte[] content,
            string contentType = "application/octet-stream",
            string cacheControl = "public, max-age=31536000",
            CancellationToken cancellationToken = default)
        {
            Files[filePath] = new StoredFile(content, contentType);
            return Task.CompletedTask;
        }

        public Task<byte[]> ReadFileAsync(string filePath, CancellationToken cancellationToken = default)
            => Task.FromResult(Files[filePath].Content);

        public Task DeleteFileAsync(string filePath, CancellationToken cancellationToken = default)
        {
            Files.Remove(filePath);
            return Task.CompletedTask;
        }

        public Task<bool> IsExistsAsync(string filePath, CancellationToken cancellationToken = default)
            => Task.FromResult(Files.ContainsKey(filePath));

        public Task<string> GetFileUrlAsync(string filePath, CancellationToken cancellationToken = default)
            => Task.FromResult($"https://storage.test/{filePath}");

        public string? GetFileNameByUrl(string url) => null;

        public Task CloseAsync() => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed record StoredFile(byte[] Content, string ContentType);
}