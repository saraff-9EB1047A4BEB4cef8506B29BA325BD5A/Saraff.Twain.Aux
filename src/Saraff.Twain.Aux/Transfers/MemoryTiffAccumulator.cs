using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Saraff.Tiff;
using Saraff.Tiff.Core;
using Saraff.Twain.Aux.Contracts;

namespace Saraff.Twain.Aux.Transfers;

/// <summary>
/// Assembles uncompressed TWAIN MemXfer chunks into an uncompressed TIFF.
/// Saraff.Tiff is a low-level writer: it does not decode or compress pixels.
/// </summary>
public sealed class MemoryTiffAccumulator
{
    private readonly ImageInfoDto _info;
    private readonly ColorPaletteDto? _palette;
    private readonly List<MemChunkDto> _chunks = new List<MemChunkDto>();
    private readonly long _maxBytes;
    private readonly TiffCompression _compression;
    private readonly ITiffCompressionService _compressionService;
    private long _totalBytes;

    public MemoryTiffAccumulator(
        ImageInfoDto info,
        ColorPaletteDto? palette,
        long maxBytes,
        TiffCompression compression = TiffCompression.NONE,
        ITiffCompressionService? compressionService = null)
    {
        this._info = info ?? throw new ArgumentNullException(nameof(info));
        this._palette = palette;
        this._maxBytes = maxBytes > 0 ? maxBytes : 256L * 1024 * 1024;
        this._compression = compression;
        this._compressionService = compressionService ?? new TiffCompressionService();

        MemoryTiffPageBuilder.Validate(this._info);
    }

    public bool Add(MemChunkDto chunk)
    {
        if (chunk is null)
        {
            throw new ArgumentNullException(nameof(chunk));
        }

        if (this._totalBytes + chunk.Data.Length > this._maxBytes)
        {
            return false;
        }

        this._chunks.Add(chunk);
        this._totalBytes += chunk.Data.Length;
        return true;
    }

    public byte[]? BuildTiff(out string? error)
    {
        var page = MemoryTiffPageBuilder.Build(
            this._info,
            this._palette,
            this._chunks,
            this._maxBytes,
            this._compression,
            this._compressionService,
            out error);
        if (page is null)
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream();
            using var writer = TiffWriter.Create(stream);
            var owner = writer.WriteHeader();
            MemoryTiffPageBuilder.WritePage(writer, owner, page);
            writer.Flush();
            return stream.ToArray();
        }
        catch (Exception exception)
        {
            error = "TIFF assembly failed: " + exception.Message;
            return null;
        }
    }
}

/// <summary>
/// Accumulates multiple images into one multi-page TIFF and sends it once at AcquireCompleted.
/// </summary>
public sealed class MemoryMultipageTiffAccumulator : IDisposable
{
    private readonly MemoryStream _stream = new MemoryStream();
    private readonly TiffWriter _writer;
    private readonly long _maxBytes;
    private readonly TiffCompression _compression;
    private readonly ITiffCompressionService _compressionService;
    private TiffHandle _owner;
    private bool _finished;

    public MemoryMultipageTiffAccumulator(
        long maxBytes,
        TiffCompression compression = TiffCompression.NONE,
        ITiffCompressionService? compressionService = null)
    {
        this._maxBytes = maxBytes > 0 ? maxBytes : 512L * 1024 * 1024;
        this._compression = compression;
        this._compressionService = compressionService ?? new TiffCompressionService();
        this._writer = TiffWriter.Create(this._stream);
        this._owner = this._writer.WriteHeader();
    }

    public int PageCount { get; private set; }

    public void AddPage(ImageInfoDto info, ColorPaletteDto? palette, IReadOnlyList<MemChunkDto> chunks)
    {
        if (this._finished)
        {
            throw new InvalidOperationException("The multi-page TIFF is already finished.");
        }

        var page = MemoryTiffPageBuilder.Build(
            info,
            palette,
            chunks,
            this._maxBytes,
            this._compression,
            this._compressionService,
            out var error);
        if (page is null)
        {
            throw new InvalidOperationException(error ?? "TIFF page assembly failed.");
        }

        this._owner = MemoryTiffPageBuilder.WritePage(this._writer, this._owner, page);
        this.PageCount++;

        if (this._stream.Length > this._maxBytes)
        {
            throw new InvalidOperationException("Multi-page TIFF exceeds the configured size limit.");
        }
    }

    public byte[]? Finish(out string? error)
    {
        error = null;
        if (this._finished)
        {
            error = "The multi-page TIFF is already finished.";
            return null;
        }

        try
        {
            this._writer.Flush();
            this._finished = true;
            if (this._stream.Length > this._maxBytes)
            {
                error = "Multi-page TIFF exceeds the configured size limit.";
                return null;
            }

            return this._stream.ToArray();
        }
        catch (Exception exception)
        {
            error = "Multi-page TIFF assembly failed: " + exception.Message;
            return null;
        }
    }

    public void Dispose()
    {
        this._writer.Dispose();
        this._stream.Dispose();
    }
}

internal sealed class TiffPage
{
    public byte[] Payload { get; set; } = Array.Empty<byte>();

    public int ByteCount { get; set; }

    public TiffCompression Compression { get; set; }

    public List<ITag> Tags { get; set; } = new List<ITag>();
}

internal static class MemoryTiffPageBuilder
{
    public static void Validate(ImageInfoDto info)
    {
        if (info.Compression != 0)
        {
            throw new NotSupportedException(
                "MemoryTiff supports only uncompressed MemXfer chunks (Compression=None). Use TransferMode.Memory for compressed transfers.");
        }

        if (info.PlanarChunky != 0)
        {
            throw new NotSupportedException("MemoryTiff does not support planar MemXfer chunks yet.");
        }

        if (info.BitsPerPixel < 8)
        {
            throw new NotSupportedException("MemoryTiff supports 8/16/24/32/48/64 bpp MemXfer chunks.");
        }
    }

    public static TiffPage? Build(
        ImageInfoDto info,
        ColorPaletteDto? palette,
        IReadOnlyList<MemChunkDto> chunks,
        long maxBytes,
        TiffCompression compression,
        ITiffCompressionService compressionService,
        out string? error)
    {
        error = null;
        Validate(info);

        var width = info.ImageWidth > 0 ? info.ImageWidth : info.Width;
        var height = info.ImageLength > 0 ? info.ImageLength : info.Length;
        if (width <= 0 || height <= 0)
        {
            error = "Invalid MemXfer image dimensions.";
            return null;
        }

        var bitsPerPixel = info.BitsPerPixel;
        var samples = info.SamplesPerPixel > 0 ? info.SamplesPerPixel : InferSamples(bitsPerPixel);
        if (samples <= 0 || bitsPerPixel % samples != 0)
        {
            error = "BitsPerPixel is not divisible by SamplesPerPixel.";
            return null;
        }

        var bitsPerSample = bitsPerPixel / samples;
        var bytesPerPixel = (bitsPerPixel + 7) / 8;
        var stride = (int)(((long)width * bitsPerPixel + 7) / 8);
        var totalBytes = (long)stride * height;
        if (totalBytes > maxBytes || totalBytes > int.MaxValue)
        {
            error = "MemXfer TIFF exceeds the configured size limit.";
            return null;
        }

        var pixels = new byte[totalBytes];
        var covered = new bool[totalBytes];

        foreach (var chunk in chunks)
        {
            var sourceRowBytes = (int)chunk.BytesPerRow;
            if (sourceRowBytes <= 0)
            {
                sourceRowBytes = (int)chunk.Columns * bytesPerPixel;
            }

            var pixelBytes = (int)chunk.Columns * bytesPerPixel;
            if (pixelBytes <= 0)
            {
                pixelBytes = sourceRowBytes;
            }

            var rows = (int)chunk.Rows;
            for (var row = 0; row < rows; row++)
            {
                var destinationRow = (int)chunk.YOffset + row;
                if (destinationRow < 0 || destinationRow >= height)
                {
                    continue;
                }

                var sourceOffset = row * sourceRowBytes;
                if (sourceOffset < 0 || sourceOffset >= chunk.Data.Length)
                {
                    break;
                }

                var destinationOffset = destinationRow * stride + (int)chunk.XOffset * bytesPerPixel;
                if (destinationOffset < 0 || destinationOffset >= pixels.Length)
                {
                    continue;
                }

                var copy = Math.Min(pixelBytes, stride - (int)chunk.XOffset * bytesPerPixel);
                copy = Math.Min(copy, chunk.Data.Length - sourceOffset);
                copy = Math.Min(copy, pixels.Length - destinationOffset);
                if (copy <= 0)
                {
                    continue;
                }

                Buffer.BlockCopy(chunk.Data, sourceOffset, pixels, destinationOffset, copy);
                for (var index = 0; index < copy; index++)
                {
                    covered[destinationOffset + index] = true;
                }
            }
        }

        if (covered.Any(value => !value))
        {
            error = "MemXfer chunks do not cover the complete image.";
            return null;
        }

        byte[] payload;
        try
        {
            payload = compression == TiffCompression.NONE
                ? pixels
                : compressionService.Compress(
                    compression,
                    pixels,
                    BuildCodecContext(width, height, bitsPerSample, samples));
        }
        catch (Exception exception)
        {
            error = "TIFF compression failed: " + exception.Message;
            return null;
        }

        var photometric = samples >= 3
            ? TiffPhotoMetric.RGB
            : palette is not null && bitsPerPixel <= 8
                ? TiffPhotoMetric.Palette
                : TiffPhotoMetric.BlackIsZero;

        var tags = new List<ITag>
        {
            Tag<uint>.Create(TiffTags.ImageWidth, (uint)width),
            Tag<uint>.Create(TiffTags.ImageLength, (uint)height),
            Tag<ushort>.Create(TiffTags.BitsPerSample, Enumerable.Repeat((ushort)bitsPerSample, samples).ToArray()),
            Tag<ushort>.Create(TiffTags.SamplesPerPixel, (ushort)samples),
            Tag<TiffCompression>.Create(TiffTags.Compression, compression),
            Tag<TiffPhotoMetric>.Create(TiffTags.PhotometricInterpretation, photometric),
            Tag<TiffPlanarConfig>.Create(TiffTags.PlanarConfiguration, TiffPlanarConfig.CONTIG),
            Tag<uint>.Create(TiffTags.RowsPerStrip, (uint)height),
            Tag<uint>.Create(TiffTags.StripByteCounts, (uint)payload.Length),
        };

        if (samples == 4)
        {
            tags.Add(Tag<TiffExtraSamples>.Create(TiffTags.ExtraSamples, TiffExtraSamples.UNASSALPHA));
        }

        if (info.XResolution > 0)
        {
            tags.Add(Tag<TiffRational>.Create(
                TiffTags.XResolution,
                new TiffRational((long)Math.Round(info.XResolution * 100), 100)));
        }

        if (info.YResolution > 0)
        {
            tags.Add(Tag<TiffRational>.Create(
                TiffTags.YResolution,
                new TiffRational((long)Math.Round(info.YResolution * 100), 100)));
        }

        if (info.XResolution > 0 || info.YResolution > 0)
        {
            tags.Add(Tag<TiffResolutionUnit>.Create(TiffTags.ResolutionUnit, TiffResolutionUnit.INCH));
        }

        if (photometric == TiffPhotoMetric.Palette)
        {
            var entries = 1 << bitsPerPixel;
            var colorMap = new ushort[entries * 3];
            for (var index = 0; index < entries; index++)
            {
                var color = palette is not null && index < palette.Entries.Length
                    ? Color.FromArgb(palette.Entries[index])
                    : Color.FromArgb(index, index, index);
                colorMap[index] = (ushort)(color.R * 257);
                colorMap[entries + index] = (ushort)(color.G * 257);
                colorMap[entries * 2 + index] = (ushort)(color.B * 257);
            }

            tags.Add(Tag<ushort>.Create(TiffTags.ColorMap, colorMap));
        }

        return new TiffPage
        {
            Payload = payload,
            ByteCount = payload.Length,
            Compression = compression,
            Tags = tags
        };
    }

    public static TiffHandle WritePage(TiffWriter writer, TiffHandle owner, TiffPage page)
    {
        var dataHandle = writer.WriteData(page.Payload);
        var tags = new List<ITag>(page.Tags)
        {
            Tag<TiffHandle>.Create(TiffTags.StripOffsets, dataHandle)
        };
        return writer.WriteImageFileDirectory(owner, tags);
    }

    private static TiffCodecContext BuildCodecContext(int width, int height, int bitsPerSample, int samples)
    {
        var tags = new Dictionary<TiffTags, object>
        {
            [TiffTags.ImageWidth] = (uint)width,
            [TiffTags.ImageLength] = (uint)height,
            [TiffTags.RowsPerStrip] = (uint)height,
            [TiffTags.BitsPerSample] = Enumerable.Repeat((ushort)bitsPerSample, samples).ToArray(),
            [TiffTags.SamplesPerPixel] = (ushort)samples,
            [TiffTags.PlanarConfiguration] = (ushort)TiffPlanarConfig.CONTIG
        };
        return new TiffCodecContext(TiffByteOrder.LittleEndian, tags);
    }

    private static int InferSamples(int bitsPerPixel) => bitsPerPixel switch
    {
        24 or 48 => 3,
        32 or 64 => 4,
        _ => 1
    };
}
