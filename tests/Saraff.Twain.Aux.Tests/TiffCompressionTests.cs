using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Saraff.Tiff;
using Saraff.Tiff.Core;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Transfers;
using Xunit;

namespace Saraff.Twain.Aux.Tests;

public sealed class TiffCompressionTests
{
    private static readonly (TiffCompression Compression, string Name)[] Codecs =
    {
        (TiffCompression.NONE, "NONE"),
        (TiffCompression.PACKBITS, "PACKBITS"),
        (TiffCompression.LZW, "LZW"),
        (TiffCompression.ADOBE_DEFLATE, "ADOBE_DEFLATE"),
        (TiffCompression.DEFLATE, "DEFLATE")
    };

    [Fact]
    public void ServiceListsBuiltInCodecs()
    {
        var service = new TiffCompressionService();
        var supported = service.GetSupported();

        foreach (var codec in Codecs)
        {
            Assert.Contains(supported, item => item.Id == (int)codec.Compression && item.Name == codec.Name);
        }
    }

    [Fact]
    public void ResolvesNamesAndIds()
    {
        var service = new TiffCompressionService();

        var byName = service.Resolve("lzw", out var name);
        var byId = service.Resolve("5", out var idName);

        Assert.Equal(TiffCompression.LZW, byName);
        Assert.Equal(TiffCompression.LZW, byId);
        Assert.Equal("LZW", name);
        Assert.Equal("LZW", idName);
    }

    [Fact]
    public void NullCompressionMeansNone()
    {
        var service = new TiffCompressionService();
        Assert.Equal(TiffCompression.NONE, service.Resolve(null, out _));
        Assert.Equal(TiffCompression.NONE, service.Resolve("", out _));
    }

    [Fact]
    public void UnsupportedCompressionThrows()
    {
        var service = new TiffCompressionService();
        Assert.Throws<NotSupportedException>(() => service.Resolve("JPEG", out _));
    }

    [Theory]
    [MemberData(nameof(CodecData))]
    public void SinglePageRoundTripsWithCompression(string name, int id)
    {
        _ = name;
        var compression = (TiffCompression)id;
        var service = new TiffCompressionService();
        var info = new ImageInfoDto
        {
            ImageWidth = 2,
            ImageLength = 2,
            BitsPerPixel = 24,
            SamplesPerPixel = 3,
            Compression = 0,
            PlanarChunky = 0
        };

        var accumulator = new MemoryTiffAccumulator(
            info,
            palette: null,
            maxBytes: 4096,
            compression,
            service);
        Assert.True(accumulator.Add(new MemChunkDto
        {
            Columns = 2,
            Rows = 1,
            BytesPerRow = 8,
            Data = new byte[] { 0, 0, 255, 0, 255, 0, 0, 0 }
        }));
        Assert.True(accumulator.Add(new MemChunkDto
        {
            YOffset = 1,
            Columns = 2,
            Rows = 1,
            BytesPerRow = 8,
            Data = new byte[] { 255, 0, 0, 255, 255, 255, 0, 0 }
        }));

        var tiff = accumulator.BuildTiff(out var error);
        Assert.Null(error);
        Assert.NotNull(tiff);

        using var image = Image.FromStream(new MemoryStream(tiff!));
        Assert.Equal(2, image.Width);
        Assert.Equal(2, image.Height);
    }

    [Theory]
    [MemberData(nameof(CodecData))]
    public void MultiPageRoundTripsWithCompression(string name, int id)
    {
        _ = name;
        var compression = (TiffCompression)id;
        var service = new TiffCompressionService();
        var info = new ImageInfoDto
        {
            ImageWidth = 2,
            ImageLength = 1,
            BitsPerPixel = 24,
            SamplesPerPixel = 3,
            Compression = 0,
            PlanarChunky = 0
        };

        using var accumulator = new MemoryMultipageTiffAccumulator(8192, compression, service);
        for (var page = 0; page < 2; page++)
        {
            accumulator.AddPage(info, null, new[]
            {
                new MemChunkDto
                {
                    Columns = 2,
                    Rows = 1,
                    BytesPerRow = 6,
                    Data = new byte[] { 0, 0, 255, 0, 255, 0 }
                }
            });
        }

        var tiff = accumulator.Finish(out var error);
        Assert.Null(error);
        Assert.NotNull(tiff);
        Assert.Equal(2, accumulator.PageCount);

        using var stream = new MemoryStream(tiff!);
        using var reader = TiffReader.Create(stream);
        reader.ReadHeader();
        var pages = 0;
        while (reader.ReadImageFileDirectory() != 0)
        {
            pages++;
            while (reader.ReadTag() is not null)
            {
                while (reader.ReadValue() is not null)
                {
                }
            }
        }

        Assert.Equal(2, pages);
    }

    public static IEnumerable<object[]> CodecData() => Codecs.Select(codec => new object[]
    {
        codec.Name,
        (int)codec.Compression
    });
}
