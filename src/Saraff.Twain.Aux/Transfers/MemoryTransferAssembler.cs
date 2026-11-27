using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Saraff.Twain.Aux.Client;
using Saraff.Twain.Aux.Contracts;

namespace Saraff.Twain.Aux.Transfers;

public sealed class MemoryTransferAssembler
{
    private readonly List<MemChunkDto> _chunks = new List<MemChunkDto>();
    private readonly long _maxBytes;
    private readonly bool _isMemFile;
    private readonly ColorPaletteDto? _palette;
    private long _totalBytes;

    public MemoryTransferAssembler(ImageInfoDto imageInfo, bool isMemFile, long maxBytes, ColorPaletteDto? palette = null)
    {
        this.ImageInfo = imageInfo ?? throw new ArgumentNullException(nameof(imageInfo));
        this._isMemFile = isMemFile;
        this._palette = palette;
        this._maxBytes = maxBytes > 0 ? maxBytes : 256L * 1024 * 1024;
    }

    public ImageInfoDto ImageInfo { get; }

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

    public TransferResult Build()
    {
        var result = new TransferResult
        {
            Mode = this._isMemFile ? TransferMode.MemFile : TransferMode.Memory,
            ImageInfo = this.ImageInfo,
            IsMemFile = this._isMemFile
        };

        if (this._isMemFile || this.ImageInfo.Compression != 0 || this.ImageInfo.BitsPerPixel < 8)
        {
            var data = this.ConcatChunks();
            if (data is null)
            {
                result.Error = "Memory transfer size limit exceeded.";
                return result;
            }

            result.Data = data;
            result.Image = ImageDataMaterializer.TryCreateImage(data);
            return result;
        }

        var bmp = this.BuildBmp();
        if (bmp is null)
        {
            result.Error = "Unsupported memory transfer layout.";
            return result;
        }

        result.Data = bmp;
        result.Image = ImageDataMaterializer.TryCreateImage(bmp);
        return result;
    }

    private byte[]? ConcatChunks()
    {
        if (this._totalBytes > this._maxBytes)
        {
            return null;
        }

        var data = new byte[this._totalBytes];
        var offset = 0;
        foreach (var chunk in this._chunks.OrderBy(c => c.ChunkIndex))
        {
            Buffer.BlockCopy(chunk.Data, 0, data, offset, chunk.Data.Length);
            offset += chunk.Data.Length;
        }

        return data;
    }

    private byte[]? BuildBmp()
    {
        var width = this.ImageInfo.ImageWidth > 0 ? this.ImageInfo.ImageWidth : this.ImageInfo.Width;
        var height = this.ImageInfo.ImageLength > 0 ? this.ImageInfo.ImageLength : this.ImageInfo.Length;
        var bitsPerPixel = this.ImageInfo.BitsPerPixel;
        if (width <= 0 || height <= 0 || bitsPerPixel < 8)
        {
            return null;
        }

        var stride = ((width * bitsPerPixel + 31) / 32) * 4;
        var bytesPerPixel = (bitsPerPixel + 7) / 8;
        var pixels = new byte[checked(stride * height)];

        foreach (var chunk in this._chunks)
        {
            var sourceRowBytes = (int)chunk.BytesPerRow;
            if (sourceRowBytes <= 0)
            {
                sourceRowBytes = (int)(chunk.Columns * bytesPerPixel);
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

                var copy = Math.Min(sourceRowBytes, pixels.Length - destinationOffset);
                copy = Math.Min(copy, chunk.Data.Length - sourceOffset);
                if (copy > 0)
                {
                    Buffer.BlockCopy(chunk.Data, sourceOffset, pixels, destinationOffset, copy);
                }
            }
        }

        var paletteEntries = bitsPerPixel <= 8 ? 1 << bitsPerPixel : 0;
        var paletteBytes = paletteEntries * 4;
        var fileSize = 14 + 40 + paletteBytes + pixels.Length;

        using var stream = new MemoryStream(fileSize);
        using var writer = new BinaryWriter(stream);
        writer.Write((byte)'B');
        writer.Write((byte)'M');
        writer.Write(fileSize);
        writer.Write(0);
        writer.Write(14 + 40 + paletteBytes);
        writer.Write(40);
        writer.Write(width);
        writer.Write(height);
        writer.Write((short)1);
        writer.Write((short)bitsPerPixel);
        writer.Write(0);
        writer.Write(pixels.Length);
        writer.Write(0);
        writer.Write(0);
        writer.Write(paletteEntries);
        writer.Write(0);

        for (var index = 0; index < paletteEntries; index++)
        {
            if (this._palette is not null && index < this._palette.Entries.Length)
            {
                var color = Color.FromArgb(this._palette.Entries[index]);
                writer.Write(color.B);
                writer.Write(color.G);
                writer.Write(color.R);
                writer.Write((byte)0);
            }
            else
            {
                var value = paletteEntries == 1 ? 0 : (index * 255) / Math.Max(1, paletteEntries - 1);
                writer.Write((byte)value);
                writer.Write((byte)value);
                writer.Write((byte)value);
                writer.Write((byte)0);
            }
        }

        writer.Write(pixels);
        writer.Flush();
        return stream.ToArray();
    }
}

internal static class ImageDataMaterializer
{
    public static Image? TryCreateImage(byte[] data)
    {
        try
        {
            using var stream = new MemoryStream(data, writable: false);
            using var image = Image.FromStream(stream);
            return new Bitmap(image);
        }
        catch
        {
            return null;
        }
    }
}
