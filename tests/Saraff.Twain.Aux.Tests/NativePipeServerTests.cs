using System;
using System.IO.Pipes;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Transfers;
using Xunit;

namespace Saraff.Twain.Aux.Tests;

public sealed class NativePipeServerTests
{
    [Fact]
    public async Task ReadsBmpFromClientPipe()
    {
        var name = "saraff-twain-aux-native-" + Guid.NewGuid().ToString("N");
        var server = NativePipeServer.Create(name, null, NativeImageFormat.Bmp, 4096, 5000);
        try
        {
            using var client = new NamedPipeClientStream(".", name, PipeDirection.Out, PipeOptions.Asynchronous);
            await client.ConnectAsync(5000);
            var bmp = CreateBmp();
            await client.WriteAsync(bmp, 0, bmp.Length);
            await client.FlushAsync();

            var result = await server.StartRead();
            Assert.Null(result.Error);
            Assert.NotNull(result.Data);
            Assert.Equal(bmp.Length, result.Data!.Length);
            Assert.NotNull(result.Image);
            Assert.Equal(2, result.Image!.Width);
            result.Image.Dispose();
        }
        finally
        {
            await server.DisposeAsync();
        }
    }

    private static byte[] CreateBmp()
    {
        const int width = 2;
        const int height = 1;
        const int stride = 8;
        const int fileSize = 14 + 40 + stride;
        var data = new byte[fileSize];

        data[0] = (byte)'B';
        data[1] = (byte)'M';
        WriteInt32(data, 2, fileSize);
        WriteInt32(data, 10, 54);
        WriteInt32(data, 14, 40);
        WriteInt32(data, 18, width);
        WriteInt32(data, 22, height);
        WriteInt16(data, 26, 1);
        WriteInt16(data, 28, 24);
        WriteInt32(data, 34, stride);
        data[54] = 0;
        data[55] = 0;
        data[56] = 255;
        data[57] = 0;
        data[58] = 255;
        data[59] = 0;
        return data;
    }

    private static void WriteInt32(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)value;
        buffer[offset + 1] = (byte)(value >> 8);
        buffer[offset + 2] = (byte)(value >> 16);
        buffer[offset + 3] = (byte)(value >> 24);
    }

    private static void WriteInt16(byte[] buffer, int offset, short value)
    {
        buffer[offset] = (byte)value;
        buffer[offset + 1] = (byte)(value >> 8);
    }
}
