using System.Drawing;
using Saraff.Twain.Aux.Contracts;

namespace Saraff.Twain.Aux.Client;

public sealed class TransferResult
{
    public TransferMode Mode { get; set; }

    public NativeImageFormat Format { get; set; }

    public byte[]? Data { get; set; }

    public Image? Image { get; set; }

    public string? FilePath { get; set; }

    public ImageInfoDto? ImageInfo { get; set; }

    public bool IsMemFile { get; set; }

    public int PageCount { get; set; } = 1;

    public string? TiffCompression { get; set; }

    public string? Error { get; set; }
}
