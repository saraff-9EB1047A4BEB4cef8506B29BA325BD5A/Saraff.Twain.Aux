using System;
using System.Drawing;
using System.IO;
using Saraff.Twain;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Transfers;
using Xunit;

namespace Saraff.Twain.Aux.Tests;

public sealed class MemoryAndImageConversionTests
{
    [Fact]
    public void MemoryAssemblerBuildsBmpFromChunks()
    {
        var assembler = new MemoryTransferAssembler(
            new ImageInfoDto
            {
                ImageWidth = 2,
                ImageLength = 2,
                BitsPerPixel = 24,
                Compression = 0
            },
            isMemFile: false,
            maxBytes: 1024);

        // Two rows, 2 pixels x 3 bytes = 6 bytes, DWORD-aligned row = 8 bytes.
        Assert.True(assembler.Add(new MemChunkDto
        {
            ImageIndex = 0,
            ChunkIndex = 0,
            Columns = 2,
            Rows = 1,
            BytesPerRow = 8,
            Data = new byte[] { 0, 0, 255, 0, 255, 0, 0, 0 }
        }));
        Assert.True(assembler.Add(new MemChunkDto
        {
            ImageIndex = 0,
            ChunkIndex = 1,
            YOffset = 1,
            Columns = 2,
            Rows = 1,
            BytesPerRow = 8,
            Data = new byte[] { 255, 0, 0, 255, 255, 255, 0, 0 }
        }));

        var result = assembler.Build();
        Assert.Null(result.Error);
        Assert.NotNull(result.Data);
        Assert.Equal((byte)'B', result.Data![0]);
        Assert.Equal((byte)'M', result.Data[1]);
        Assert.NotNull(result.Image);
        Assert.Equal(2, result.Image!.Width);
        Assert.Equal(2, result.Image.Height);
        result.Image.Dispose();
    }

    [Fact]
    public void MemoryAssemblerEnforcesLimit()
    {
        var assembler = new MemoryTransferAssembler(
            new ImageInfoDto { ImageWidth = 100, ImageLength = 100, BitsPerPixel = 24 },
            isMemFile: false,
            maxBytes: 4);

        Assert.False(assembler.Add(new MemChunkDto { Data = new byte[5] }));
    }

    [Fact]
    public void MemoryAssemblerUsesPaletteFromCapability()
    {
        var assembler = new MemoryTransferAssembler(
            new ImageInfoDto { ImageWidth = 1, ImageLength = 1, BitsPerPixel = 8, Compression = 0 },
            isMemFile: false,
            maxBytes: 1024,
            palette: new ColorPaletteDto { Entries = new[] { unchecked((int)0xFF0000FF) } });

        Assert.True(assembler.Add(new MemChunkDto
        {
            Columns = 1,
            Rows = 1,
            BytesPerRow = 4,
            Data = new byte[] { 0, 0, 0, 0 }
        }));

        var result = assembler.Build();
        Assert.Null(result.Error);
        Assert.NotNull(result.Data);
        Assert.Equal(14 + 40 + (256 * 4) + 4, result.Data!.Length);
        Assert.Equal(255, result.Data[54]); // blue
        Assert.Equal(0, result.Data[55]);
        Assert.Equal(0, result.Data[56]);
    }

    [Fact]
    public void BmpImageHandlerConvertsSyntheticDib()
    {
        var dib = CreateDib24bpp(out var pixels);
        try
        {
            var provider = new FakeStreamProvider();
            var handler = new BmpImageHandler();
            using var output = handler.PtrToStream(dib, provider);
            output.Position = 0;

            var data = ReadAll(output);
            Assert.Equal((byte)'B', data[0]);
            Assert.Equal((byte)'M', data[1]);

            using var image = Image.FromStream(new MemoryStream(data));
            Assert.Equal(2, image.Width);
            Assert.Equal(1, image.Height);
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FreeHGlobal(dib);
        }
    }

    [Fact]
    public void TiffImageHandlerConvertsSyntheticDib()
    {
        var dib = CreateDib24bpp(out _);
        try
        {
            var provider = new FakeStreamProvider();
            var handler = new TiffImageHandler();
            using var output = handler.PtrToStream(dib, provider);
            output.Position = 0;

            var data = ReadAll(output);
            using var image = Image.FromStream(new MemoryStream(data));
            Assert.Equal(System.Drawing.Imaging.ImageFormat.Tiff.Guid, image.RawFormat.Guid);
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FreeHGlobal(dib);
        }
    }

    private static IntPtr CreateDib24bpp(out byte[] pixels)
    {
        const int headerSize = 40;
        const int width = 2;
        const int height = 1;
        const int stride = 8;
        const int imageBytes = stride * height;
        pixels = new byte[]
        {
            0, 0, 255, 0, 255, 0, 0, 0
        };

        var dib = System.Runtime.InteropServices.Marshal.AllocHGlobal(headerSize + imageBytes);
        System.Runtime.InteropServices.Marshal.Copy(new byte[headerSize + imageBytes], 0, dib, headerSize + imageBytes);
        System.Runtime.InteropServices.Marshal.WriteInt32(dib, 0, headerSize);
        System.Runtime.InteropServices.Marshal.WriteInt32(dib, 4, width);
        System.Runtime.InteropServices.Marshal.WriteInt32(dib, 8, height);
        System.Runtime.InteropServices.Marshal.WriteInt16(dib, 12, 1);
        System.Runtime.InteropServices.Marshal.WriteInt16(dib, 14, 24);
        System.Runtime.InteropServices.Marshal.WriteInt32(dib, 16, 0);
        System.Runtime.InteropServices.Marshal.WriteInt32(dib, 20, imageBytes);
        System.Runtime.InteropServices.Marshal.Copy(pixels, 0, dib + headerSize, pixels.Length);
        return dib;
    }

    private static byte[] ReadAll(Stream stream)
    {
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private sealed class FakeStreamProvider : IStreamProvider
    {
        private readonly MemoryStream _stream = new MemoryStream();

        public Stream GetStream() => this._stream;
    }
}
