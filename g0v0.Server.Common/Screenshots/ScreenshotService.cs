// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Buffers.Binary;
using System.Security.Cryptography;
using g0v0.Server.Common.Database.Models;
using g0v0.Server.Common.Database.Repository;
using g0v0.Server.Common.Storage;
using osu.Framework.Imaging;

namespace g0v0.Server.Common.Screenshots;

/// <summary>Validates images and shares screenshot storage.</summary>
/// <param name="screenshots">The screenshot repository.</param>
/// <param name="storage">The shared storage.</param>
/// <param name="timeProvider">The clock.</param>
public sealed class ScreenshotService(IScreenshotRepository screenshots, IStorageService storage, TimeProvider timeProvider)
{
    /// <summary>The maximum screenshot upload size, in bytes.</summary>
    public const int MaximumUploadSize = 4 * 1024 * 1024;

    private const long MaximumPixels = 33_177_600; // One 8K frame.
    private const int MaximumDimension = 32_768; // The imaging backend rejects larger dimensions.
    private const int JpegQuality = 90;

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Stores a valid JPEG or PNG as a JPEG using the lazer content-addressed key.</summary>
    /// <param name="userId">The uploading user ID.</param>
    /// <param name="content">The uploaded bytes.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The share hash, or null for an invalid image.</returns>
    public async Task<string?> UploadAsync(int userId, byte[] content, CancellationToken cancellationToken = default)
    {
        if (content.Length is 0 or > MaximumUploadSize)
        {
            return null;
        }

        byte[]? jpeg = await NormalizeAsync(content).ConfigureAwait(false);

        if (jpeg is null)
        {
            return null;
        }

        string hash = Convert.ToHexStringLower(SHA256.HashData(jpeg));
        string path = GetStoragePath(userId, hash);
        await storage.WriteFileAsync(path, jpeg, "image/jpeg", cancellationToken: cancellationToken).ConfigureAwait(false);
        string url = await storage.GetFileUrlAsync(path, cancellationToken).ConfigureAwait(false);
        DateTimeOffset now = timeProvider.GetUtcNow();
        Screenshot screenshot = new()
        {
            Sha256Hash = hash,
            UserId = userId,
            Url = url,
            Timestamp = now,
            LastAccess = now,
        };
        await screenshots.RecordUploadAsync(screenshot, cancellationToken).ConfigureAwait(false);
        return hash;
    }

    private static string GetStoragePath(int userId, string hash)
        => FormattableString.Invariant($"screenshots/{userId}_{hash}.jpg");

    private static async Task<byte[]?> NormalizeAsync(byte[] content)
    {
        bool isJpeg = IsJpeg(content);

        if (!isJpeg && !IsPng(content))
        {
            return null;
        }

        if (!TryReadDimensions(content, isJpeg, out int width, out int height)
            || width > MaximumDimension
            || height > MaximumDimension
            || (long)width * height > MaximumPixels)
        {
            return null;
        }

        try
        {
            // Decoding the whole payload rejects truncated or corrupt images and drops any alpha channel.
            using Image<Rgba32> image = Image.Load<Rgba32>(content);

            if (isJpeg)
            {
                return content;
            }

            using MemoryStream output = new();
            await image.SaveAsJpegAsync(output, JpegQuality).ConfigureAwait(false);
            return output.ToArray();
        }
        catch (InvalidDataException)
        {
            // The imaging backend reports malformed image contents as InvalidDataException.
            return null;
        }
    }

    private static bool TryReadDimensions(byte[] content, bool isJpeg, out int width, out int height)
        => isJpeg ? TryReadJpegDimensions(content, out width, out height) : TryReadPngDimensions(content, out width, out height);

    private static bool TryReadPngDimensions(byte[] content, out int width, out int height)
    {
        width = 0;
        height = 0;

        if (content.Length < 24
            || BinaryPrimitives.ReadUInt32BigEndian(content.AsSpan(8, 4)) != 13
            || !content.AsSpan(12, 4).SequenceEqual("IHDR"u8))
        {
            return false;
        }

        width = (int)BinaryPrimitives.ReadUInt32BigEndian(content.AsSpan(16, 4));
        height = (int)BinaryPrimitives.ReadUInt32BigEndian(content.AsSpan(20, 4));
        return true;
    }

    private static bool TryReadJpegDimensions(byte[] content, out int width, out int height)
    {
        width = 0;
        height = 0;
        int offset = 2;

        while (offset + 4 <= content.Length)
        {
            if (content[offset] != 0xFF)
            {
                return false;
            }

            while (offset < content.Length && content[offset] == 0xFF)
            {
                offset++;
            }

            if (offset >= content.Length)
            {
                return false;
            }

            byte marker = content[offset++];

            if (marker == 0x00)
            {
                return false;
            }

            if (marker is 0x01 or >= 0xD0 and <= 0xD9)
            {
                continue;
            }

            if (marker == 0xDA || offset + 2 > content.Length)
            {
                return false;
            }

            int length = BinaryPrimitives.ReadUInt16BigEndian(content.AsSpan(offset, 2));

            if (length < 2 || offset + length > content.Length)
            {
                return false;
            }

            if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
            {
                if (length < 7)
                {
                    return false;
                }

                height = BinaryPrimitives.ReadUInt16BigEndian(content.AsSpan(offset + 3, 2));
                width = BinaryPrimitives.ReadUInt16BigEndian(content.AsSpan(offset + 5, 2));
                return width > 0 && height > 0;
            }

            offset += length;
        }

        return false;
    }

    private static bool IsJpeg(byte[] content)
        => content is [0xFF, 0xD8, 0xFF, ..];

    private static bool IsPng(byte[] content)
        => content.AsSpan().StartsWith(PngSignature);
}