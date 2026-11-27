using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using Saraff.Twain;

namespace Saraff.Twain.Aux.Transfers;

/// <summary>
/// Converts a packed DIB pointer (TW_IMAGEINFO native transfer) into a BMP stream.
/// The built-in DibToImage/Tiff handlers in Saraff.Twain 1.0.34 are internal.
/// </summary>
public static class DibImageConverter
{
    public static Stream WriteBmp(IntPtr dib, Stream output)
    {
        if (dib == IntPtr.Zero)
        {
            throw new ArgumentException("DIB pointer is null.", nameof(dib));
        }

        var headerSize = Marshal.ReadInt32(dib, 0);
        if (headerSize < 40 || headerSize > 4096)
        {
            throw new InvalidDataException("Invalid DIB header size: " + headerSize + ".");
        }

        var header = new byte[headerSize];
        Marshal.Copy(dib, header, 0, headerSize);

        var width = BitConverter.ToInt32(header, 4);
        var height = BitConverter.ToInt32(header, 8);
        var bitCount = BitConverter.ToInt16(header, 14);
        var compression = BitConverter.ToInt32(header, 16);
        var sizeImage = BitConverter.ToInt32(header, 20);
        var clrUsed = BitConverter.ToInt32(header, 32);

        if (width <= 0 || height == 0 || bitCount <= 0)
        {
            throw new InvalidDataException("Invalid DIB dimensions.");
        }

        if (clrUsed < 0 || sizeImage < 0)
        {
            throw new InvalidDataException("Invalid DIB palette or image size.");
        }

        if (bitCount <= 8)
        {
            var maximumPalette = 1 << bitCount;
            if (clrUsed > maximumPalette)
            {
                throw new InvalidDataException("Invalid DIB palette size.");
            }
        }
        else if (clrUsed > 256)
        {
            throw new InvalidDataException("Invalid DIB palette size.");
        }

        var absoluteHeight = Math.Abs(height);
        var stride = ((width * bitCount + 31) / 32) * 4;
        var imageBytes = sizeImage > 0 ? (long)sizeImage : (long)stride * absoluteHeight;
        if (imageBytes <= 0 && compression != 0)
        {
            throw new InvalidDataException("DIB size cannot be determined.");
        }

        var paletteEntries = clrUsed > 0
            ? clrUsed
            : bitCount <= 8 ? 1 << bitCount : 0;
        var paletteBytes = (long)paletteEntries * 4;
        var dibBytes = headerSize + paletteBytes + imageBytes;
        if (dibBytes > int.MaxValue || imageBytes > int.MaxValue)
        {
            throw new InvalidDataException("DIB is too large.");
        }

        var fileSize = 14 + dibBytes;
        var offset = 14 + headerSize + paletteBytes;

        var prefix = new byte[14 + headerSize];
        prefix[0] = (byte)'B';
        prefix[1] = (byte)'M';
        WriteInt32(prefix, 2, (int)fileSize);
        WriteInt32(prefix, 10, (int)offset);
        Buffer.BlockCopy(header, 0, prefix, 14, headerSize);
        output.Write(prefix, 0, prefix.Length);

        CopyFromDib(dib + headerSize, output, (int)(paletteBytes + imageBytes));
        return output;
    }

    private static void CopyFromDib(IntPtr source, Stream output, int count)
    {
        var buffer = new byte[64 * 1024];
        var remaining = count;
        var offset = 0;
        while (remaining > 0)
        {
            var block = Math.Min(buffer.Length, remaining);
            Marshal.Copy(source + offset, buffer, 0, block);
            output.Write(buffer, 0, block);
            offset += block;
            remaining -= block;
        }
    }

    private static void WriteInt32(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)value;
        buffer[offset + 1] = (byte)(value >> 8);
        buffer[offset + 2] = (byte)(value >> 16);
        buffer[offset + 3] = (byte)(value >> 24);
    }
}

public sealed class BmpImageHandler : IImageHandler
{
    public Stream PtrToStream(IntPtr ptr, IStreamProvider provider)
    {
        var output = provider?.GetStream() ?? new MemoryStream();
        return DibImageConverter.WriteBmp(ptr, output);
    }
}

public sealed class TiffImageHandler : IImageHandler
{
    public Stream PtrToStream(IntPtr ptr, IStreamProvider provider)
    {
        var output = provider?.GetStream() ?? new MemoryStream();
        using (var bmp = new MemoryStream())
        {
            DibImageConverter.WriteBmp(ptr, bmp);
            bmp.Position = 0;
            using var bitmap = new Bitmap(bmp);
            using var tiff = new MemoryStream();
            bitmap.Save(tiff, ImageFormat.Tiff);
            tiff.Position = 0;
            tiff.CopyTo(output);
        }

        output.Flush();
        return output;
    }
}

public static class ImageHandlerFactory
{
    public static IImageHandler Create(Saraff.Twain.Aux.Contracts.NativeImageFormat format)
        => format == Saraff.Twain.Aux.Contracts.NativeImageFormat.Tiff
            ? (IImageHandler)new TiffImageHandler()
            : new BmpImageHandler();
}
