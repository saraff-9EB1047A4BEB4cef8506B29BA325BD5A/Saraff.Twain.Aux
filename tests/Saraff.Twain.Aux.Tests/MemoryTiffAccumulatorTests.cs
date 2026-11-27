using System;
using System.Drawing;
using System.IO;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Transfers;
using Xunit;

namespace Saraff.Twain.Aux.Tests;

public sealed class MemoryTiffAccumulatorTests
{
    [Fact]
    public void AssemblesRgbChunksWithRowPadding()
    {
        var accumulator = new MemoryTiffAccumulator(
            new ImageInfoDto
            {
                ImageWidth = 2,
                ImageLength = 2,
                BitsPerPixel = 24,
                SamplesPerPixel = 3,
                Compression = 0,
                PlanarChunky = 0
            },
            palette: null,
            maxBytes: 1024);

        Assert.True(accumulator.Add(new MemChunkDto
        {
            ChunkIndex = 0,
            Columns = 2,
            Rows = 1,
            BytesPerRow = 8,
            Data = new byte[] { 0, 0, 255, 0, 255, 0, 0, 0 }
        }));
        Assert.True(accumulator.Add(new MemChunkDto
        {
            ChunkIndex = 1,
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
        Assert.Equal(System.Drawing.Imaging.ImageFormat.Tiff.Guid, image.RawFormat.Guid);
    }

    [Fact]
    public void AssemblesIndexedChunksWithPalette()
    {
        var palette = new ColorPaletteDto { Entries = new[] { unchecked((int)0xFF0000FF), unchecked((int)0xFF00FF00) } };
        var accumulator = new MemoryTiffAccumulator(
            new ImageInfoDto
            {
                ImageWidth = 2,
                ImageLength = 1,
                BitsPerPixel = 8,
                SamplesPerPixel = 1,
                Compression = 0,
                PlanarChunky = 0
            },
            palette,
            maxBytes: 1024);

        Assert.True(accumulator.Add(new MemChunkDto
        {
            Columns = 2,
            Rows = 1,
            BytesPerRow = 4,
            Data = new byte[] { 0, 1, 0, 0 }
        }));

        var tiff = accumulator.BuildTiff(out var error);
        Assert.Null(error);
        Assert.NotNull(tiff);

        using var image = Image.FromStream(new MemoryStream(tiff!));
        Assert.Equal(2, image.Width);
        Assert.Equal(1, image.Height);
    }

    [Fact]
    public void AssemblesMultipageTiff()
    {
        var info = new ImageInfoDto
        {
            ImageWidth = 2,
            ImageLength = 1,
            BitsPerPixel = 24,
            SamplesPerPixel = 3,
            Compression = 0,
            PlanarChunky = 0
        };

        using var accumulator = new MemoryMultipageTiffAccumulator(4096);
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
        using var reader = Saraff.Tiff.TiffReader.Create(stream);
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

    [Fact]
    public void RejectsCompressedChunks()
    {
        Assert.Throws<NotSupportedException>(() => new MemoryTiffAccumulator(
            new ImageInfoDto
            {
                ImageWidth = 2,
                ImageLength = 2,
                BitsPerPixel = 24,
                SamplesPerPixel = 3,
                Compression = 6
            },
            palette: null,
            maxBytes: 1024));
    }

    [Fact]
    public void RejectsIncompleteCoverage()
    {
        var accumulator = new MemoryTiffAccumulator(
            new ImageInfoDto
            {
                ImageWidth = 2,
                ImageLength = 2,
                BitsPerPixel = 24,
                SamplesPerPixel = 3,
                Compression = 0
            },
            palette: null,
            maxBytes: 1024);

        Assert.True(accumulator.Add(new MemChunkDto
        {
            Columns = 2,
            Rows = 1,
            BytesPerRow = 6,
            Data = new byte[6]
        }));

        Assert.Null(accumulator.BuildTiff(out var error));
        Assert.Contains("complete image", error, StringComparison.OrdinalIgnoreCase);
    }
}
