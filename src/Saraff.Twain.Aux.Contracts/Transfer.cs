using System;

namespace Saraff.Twain.Aux.Contracts;

public sealed class ParentWindowDto
{
    public ParentWindowMode Mode { get; set; } = ParentWindowMode.Host;

    public long Handle { get; set; }
}

public sealed class AcquireRequest
{
    public TransferMode Mode { get; set; } = TransferMode.Auto;

    public bool ShowUI { get; set; } = true;

    public bool DisableAfterAcquire { get; set; } = true;

    public ParentWindowDto? ParentWindow { get; set; }

    public TransferOptions? Transfer { get; set; }
}

public sealed class TransferOptions
{
    public NativeImageFormat NativeFormat { get; set; } = NativeImageFormat.Bmp;

    public int? PipeConnectTimeoutMs { get; set; }

    public long? MaxNativeImageBytes { get; set; }

    public string? FilePath { get; set; }

    public string? TransferDirectory { get; set; }

    public long? MaxMemoryBytes { get; set; }

    public long? MaxTiffBytes { get; set; }

    public string? ClientUserSid { get; set; }

    public string? TiffCompression { get; set; }

    public bool DeleteAfterTransfer { get; set; } = true;
}

public sealed class XferDoneDto
{
    public int ImageIndex { get; set; }

    public ImageInfoDto? ImageInfo { get; set; }

    public ExtImageInfoDto[] ExtImageInfo { get; set; } = Array.Empty<ExtImageInfoDto>();
}

public sealed class XferDoneReply
{
    public bool Cancel { get; set; }

    public NativeSinkDto? NativeSink { get; set; }
}

public sealed class NativeSinkDto
{
    public string PipeName { get; set; } = string.Empty;

    public NativeImageFormat Format { get; set; } = NativeImageFormat.Bmp;

    public int TimeoutMs { get; set; } = 30000;
}

public sealed class EndXferDto
{
    public int ImageIndex { get; set; }

    public NativeImageFormat Format { get; set; } = NativeImageFormat.Bmp;

    public long? ByteCount { get; set; }
}

public sealed class EventReply
{
    public bool Cancel { get; set; }
}

public sealed class SetupMemXferDto
{
    public int ImageIndex { get; set; }

    public ImageInfoDto? ImageInfo { get; set; }

    public uint BufferSize { get; set; }

    public ColorPaletteDto? Palette { get; set; }
}

public sealed class SetupMemXferReply
{
    public bool Cancel { get; set; }

    public uint? BufferSize { get; set; }

    public NativeSinkDto? NativeSink { get; set; }
}

public sealed class MemTiffCompletedDto
{
    public int ImageIndex { get; set; }

    public NativeImageFormat Format { get; set; } = NativeImageFormat.Tiff;

    public long? ByteCount { get; set; }

    public int PageCount { get; set; } = 1;

    public string? TiffCompression { get; set; }

    public string? Error { get; set; }
}

public sealed class MemTiffReadyDto
{
    public int PageCount { get; set; }
}

public sealed class MemChunkDto
{
    public int ImageIndex { get; set; }

    public int ChunkIndex { get; set; }

    public uint XOffset { get; set; }

    public uint YOffset { get; set; }

    public uint Columns { get; set; }

    public uint Rows { get; set; }

    public uint BytesPerRow { get; set; }

    public int Compression { get; set; }

    public byte[] Data { get; set; } = Array.Empty<byte>();
}

public sealed class SetupFileXferDto
{
    public int ImageIndex { get; set; }
}

public sealed class SetupFileXferReply
{
    public bool Cancel { get; set; }

    public string? FileName { get; set; }
}

public sealed class FileXferDto
{
    public int ImageIndex { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string Format { get; set; } = string.Empty;

    public long? Size { get; set; }
}

public sealed class FileInfoDto
{
    public string FileName { get; set; } = string.Empty;

    public string Format { get; set; } = string.Empty;

    public long Size { get; set; }
}

public sealed class ImageInfoDto
{
    public int Width { get; set; }

    public int Length { get; set; }

    public int ImageWidth { get; set; }

    public int ImageLength { get; set; }

    public int BitsPerPixel { get; set; }

    public int SamplesPerPixel { get; set; }

    public int Compression { get; set; }

    public int PixelType { get; set; }

    public int PlanarChunky { get; set; }

    public double XResolution { get; set; }

    public double YResolution { get; set; }
}

public sealed class ExtImageInfoDto
{
    public int InfoId { get; set; }

    public string? Value { get; set; }
}

public sealed class ImageIndexRequest
{
    public int Index { get; set; }
}
