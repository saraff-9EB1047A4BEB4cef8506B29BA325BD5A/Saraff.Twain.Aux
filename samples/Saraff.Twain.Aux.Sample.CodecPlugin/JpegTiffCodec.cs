using System;
using System.IO;
using System.Linq;
using BitMiracle.LibTiff.Classic;
using Saraff.Tiff.Core;
using LtCompression = BitMiracle.LibTiff.Classic.Compression;
using LtTag = BitMiracle.LibTiff.Classic.TiffTag;
using LtTiff = BitMiracle.LibTiff.Classic.Tiff;

namespace Saraff.Twain.Aux.Sample.CodecPlugin;

/// <summary>
/// Standard TIFF JPEG strip codec implemented with BitMiracle.LibTiff.NET.
/// Supports 8-bit grayscale and 8-bit RGB chunky input.
/// </summary>
public sealed class JpegTiffCodec : ITiffCompressionCodec
{
    public TiffCompression Compression => TiffCompression.JPEG;

    public byte[] Compress(byte[] data, TiffCodecContext context)
    {
        var shape = ReadShape(context, data.Length);
        var stream = new MemoryTiffStream();
        var writer = LtTiff.ClientOpen("mem", "w", stream, stream);
        if (writer is null)
        {
            throw new InvalidOperationException("LibTiff could not open the writer stream.");
        }

        try
        {
            SetFields(writer, shape);
            var written = writer.WriteEncodedStrip(0, data, data.Length);
            if (written <= 0)
            {
                throw new InvalidOperationException("LibTiff failed to encode the JPEG strip.");
            }

            if (!writer.WriteDirectory())
            {
                throw new InvalidOperationException("LibTiff failed to write the JPEG directory.");
            }
        }
        finally
        {
            writer.Close();
        }

        stream.Stream.Position = 0;
        var reader = LtTiff.ClientOpen("mem", "r", stream, stream);
        if (reader is null)
        {
            throw new InvalidOperationException("LibTiff could not open the JPEG strip for extraction.");
        }

        try
        {
            reader.ReadDirectory();

            var size = reader.RawStripSize(0);
            if (size <= 0)
            {
                throw new InvalidOperationException("LibTiff produced an empty JPEG strip.");
            }

            var encoded = new byte[size];
            var count = reader.ReadRawStrip(0, encoded, 0, encoded.Length);
            if (count <= 0)
            {
                throw new InvalidOperationException("LibTiff failed to read the encoded JPEG strip.");
            }

            if (count == encoded.Length)
            {
                return encoded;
            }

            return encoded.Take(count).ToArray();
        }
        finally
        {
            reader.Close();
        }
    }

    public byte[] Decompress(byte[] data, TiffCodecContext context)
    {
        var shape = ReadShape(context, -1);
        var stream = new MemoryTiffStream();
        var writer = LtTiff.ClientOpen("mem", "w", stream, stream);
        if (writer is null)
        {
            throw new InvalidOperationException("LibTiff could not open the decoder stream.");
        }

        try
        {
            SetFields(writer, shape);
            var written = writer.WriteRawStrip(0, data, data.Length);
            if (written <= 0)
            {
                throw new InvalidOperationException("LibTiff failed to write the JPEG strip.");
            }

            writer.WriteDirectory();
        }
        finally
        {
            writer.Close();
        }

        stream.Stream.Position = 0;
        var reader = LtTiff.ClientOpen("mem", "r", stream, stream);
        if (reader is null)
        {
            throw new InvalidOperationException("LibTiff could not open the decoder stream.");
        }

        try
        {
            reader.ReadDirectory();

            var decoded = new byte[shape.Width * shape.Height * shape.Samples];
            var count = reader.ReadEncodedStrip(0, decoded, 0, decoded.Length);
            if (count <= 0)
            {
                throw new InvalidOperationException("LibTiff failed to decode the JPEG strip.");
            }

            return count == decoded.Length ? decoded : decoded.Take(count).ToArray();
        }
        finally
        {
            reader.Close();
        }
    }

    private static void SetFields(LtTiff tiff, Shape shape)
    {
        tiff.SetField(LtTag.IMAGEWIDTH, shape.Width);
        tiff.SetField(LtTag.IMAGELENGTH, shape.Height);
        if (shape.Samples == 3)
        {
            tiff.SetField(LtTag.BITSPERSAMPLE, 8, 8, 8);
        }
        else
        {
            tiff.SetField(LtTag.BITSPERSAMPLE, 8);
        }
        tiff.SetField(LtTag.SAMPLESPERPIXEL, shape.Samples);
        tiff.SetField(LtTag.PHOTOMETRIC, shape.Samples >= 3 ? Photometric.RGB : Photometric.MINISBLACK);
        tiff.SetField(LtTag.COMPRESSION, LtCompression.JPEG);
        tiff.SetField(LtTag.PLANARCONFIG, PlanarConfig.CONTIG);
        tiff.SetField(LtTag.ROWSPERSTRIP, shape.Height);
        tiff.SetField(LtTag.JPEGTABLESMODE, JpegTablesMode.NONE);
    }

    private static Shape ReadShape(TiffCodecContext context, int dataLength)
    {
        var width = context.GetInt32(Saraff.Tiff.Core.TiffTags.ImageWidth, 0);
        var height = context.GetInt32(Saraff.Tiff.Core.TiffTags.ImageLength, 0);
        var samples = context.GetInt32(Saraff.Tiff.Core.TiffTags.SamplesPerPixel, 0);
        var bits = context.GetInt32Array(Saraff.Tiff.Core.TiffTags.BitsPerSample);

        if (samples <= 0)
        {
            samples = bits is not null && bits.Length > 0 ? bits.Length : 1;
        }

        if (width <= 0 || height <= 0)
        {
            throw new NotSupportedException("JPEG TIFF codec requires ImageWidth/ImageLength in TiffCodecContext.");
        }

        if (samples != 1 && samples != 3)
        {
            throw new NotSupportedException("JPEG TIFF codec supports 8-bit grayscale or 8-bit RGB only.");
        }

        if (bits is not null && bits.Any(value => value != 8))
        {
            throw new NotSupportedException("JPEG TIFF codec supports only 8 bits per sample.");
        }

        if (dataLength >= 0)
        {
            var expected = width * height * samples;
            if (dataLength != expected)
            {
                throw new InvalidOperationException(
                    "JPEG TIFF codec expected " + expected + " bytes, got " + dataLength + ".");
            }
        }

        return new Shape { Width = width, Height = height, Samples = samples };
    }

    private sealed class Shape
    {
        public int Width { get; set; }

        public int Height { get; set; }

        public int Samples { get; set; }
    }
}

internal sealed class MemoryTiffStream : TiffStream
{
    public readonly MemoryStream Stream = new MemoryStream();

    public override int Read(object clientData, byte[] buffer, int offset, int count)
        => this.Stream.Read(buffer, offset, count);

    public override void Write(object clientData, byte[] buffer, int offset, int count)
        => this.Stream.Write(buffer, offset, count);

    public override long Seek(object clientData, long offset, SeekOrigin origin)
        => this.Stream.Seek(offset, origin);

    public override void Close(object clientData)
    {
    }

    public override long Size(object clientData) => this.Stream.Length;
}
