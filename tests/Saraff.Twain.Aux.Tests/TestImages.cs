using System;

namespace Saraff.Twain.Aux.Tests;

internal static class TestImages
{
    public static byte[] CreateBmp()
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

    public static byte[] CreateBmpPixels() => new byte[]
    {
        0, 0, 255, 0, 255, 0, 0, 0
    };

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
