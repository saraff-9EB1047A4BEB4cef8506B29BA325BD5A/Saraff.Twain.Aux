using System;
using System.Text.Json.Serialization;

namespace Saraff.Twain.Aux.Contracts;

public static class AuxProtocol
{
    public const int Major = 2;
    public const int Minor = 4;

    public static string Version => Major + "." + Minor;
}

public sealed class EmptyRequest
{
    public static EmptyRequest Instance { get; } = new EmptyRequest();
}

public enum TransferMode
{
    Auto,
    Native,
    Memory,
    MemoryTiff,
    MemoryMultipageTiff,
    MemFile,
    File
}

public enum NativeImageFormat
{
    Bmp,
    Tiff
}

public enum ParentWindowMode
{
    Host,
    Desktop,
    Handle
}

public enum CapabilityOperation
{
    Get,
    GetCurrent,
    GetDefault,
    Set,
    SetConstraint,
    Reset,
    ResetAll,
    IsSupported
}

public enum CapabilityValueKind
{
    Null,
    Bool,
    Int,
    Float,
    String,
    Enum,
    Array,
    FloatArray,
    Range,
    Rectangle
}

public enum LogLevel
{
    Trace,
    Debug,
    Information,
    Warning,
    Error
}

[Flags]
[JsonConverter(typeof(AuxFeaturesJsonConverter))]
public enum AuxFeatures
{
    None = 0,
    NativeTransfer = 1,
    MemoryTransfer = 2,
    FileTransfer = 4,
    MemFile = 8,
    DeviceEvent = 16,
    DsmPath = 32,
    MemoryTiff = 64,
    MemoryMultipageTiff = 128,
    TiffCompression = 256,
    FileSystem = 512
}
