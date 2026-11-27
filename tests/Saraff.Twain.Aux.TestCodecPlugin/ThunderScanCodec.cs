using System;
using Saraff.Tiff.Core;

namespace Saraff.Twain.Aux.TestCodecPlugin;

public sealed class ThunderScanCodec : ITiffCompressionCodec
{
    public TiffCompression Compression => TiffCompression.THUNDERSCAN;

    public byte[] Compress(byte[] data, TiffCodecContext context) => Transform(data);

    public byte[] Decompress(byte[] data, TiffCodecContext context) => Transform(data);

    private static byte[] Transform(byte[] data)
    {
        var result = new byte[data.Length];
        for (var index = 0; index < data.Length; index++)
        {
            result[index] = (byte)(data[index] ^ 0x5A);
        }

        return result;
    }
}
