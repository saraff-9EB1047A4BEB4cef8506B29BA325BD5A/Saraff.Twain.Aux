using Saraff.Twain.Aux.Contracts;

namespace Saraff.Twain.Aux.Host;

public sealed class HostOptions
{
    public string ProtocolVersion { get; set; } = AuxProtocol.Version;

    public string TwainPackageVersion { get; set; } = "1.0.34";

    public string? DsmPath { get; set; }

    public ParentWindowDto? ParentWindow { get; set; }

    public NativeImageFormat NativeFormat { get; set; } = NativeImageFormat.Bmp;

    public int MaxMessageBytes { get; set; } = 64 * 1024 * 1024;

    public long MaxNativeImageBytes { get; set; } = 512L * 1024 * 1024;

    public int ConnectTimeoutMs { get; set; } = 10000;

    public int ReadTimeoutMs { get; set; } = 60000;

    public int WriteTimeoutMs { get; set; } = 60000;

    public int ShutdownTimeoutMs { get; set; } = 5000;

    public string? TransferDirectory { get; set; }

    public bool FallbackToMemory { get; set; } = true;

    public bool EnableDeviceEvents { get; set; } = true;

    public bool MaterializeImages { get; set; } = true;

    public string? CodecPluginDirectory { get; set; }

    public bool EnableCodecPlugins { get; set; } = true;

    public bool AllowCodecOverrides { get; set; }

    public bool ContinueOnCodecPluginError { get; set; }
}
