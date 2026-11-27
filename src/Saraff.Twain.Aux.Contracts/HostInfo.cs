namespace Saraff.Twain.Aux.Contracts;

public sealed class HelloRequest
{
    public string ProtocolVersion { get; set; } = AuxProtocol.Version;

    public string? ClientVersion { get; set; }

    public string? ClientUserSid { get; set; }

    public string? TransferDirectory { get; set; }
}

public sealed class TiffCompressionInfo
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsBuiltIn { get; set; }
}

public sealed class HostInfo
{
    public string ProtocolVersion { get; set; } = AuxProtocol.Version;

    public string AuxVersion { get; set; } = "0.0.0";

    public string TwainPackageVersion { get; set; } = "1.0.34";

    public string TwainAssemblyVersion { get; set; } = string.Empty;

    public string Bitness { get; set; } = string.Empty;

    public string? UserSid { get; set; }

    public string? DsmPath { get; set; }

    public AuxFeatures Features { get; set; }

    public TiffCompressionInfo[] TiffCompressions { get; set; } = System.Array.Empty<TiffCompressionInfo>();
}

public sealed class SourceInfo
{
    public int Index { get; set; }

    public string ProductName { get; set; } = string.Empty;

    public bool IsTwain2Compatible { get; set; }

    public SourceIdentityDto? Identity { get; set; }
}

public sealed class SourceIdentityDto
{
    public uint Id { get; set; }

    public int Version { get; set; }

    public int ProtocolMajor { get; set; }

    public int ProtocolMinor { get; set; }

    public uint SupportedGroups { get; set; }

    public string? Manufacturer { get; set; }

    public string? Family { get; set; }

    public string? ProductFamily { get; set; }

    public string? ProductName { get; set; }
}

public sealed class SourceIndexRequest
{
    public int Index { get; set; }
}

public sealed class SetSourceRequest
{
    public int Index { get; set; }
}

public sealed class HostState
{
    public bool IsDsmOpen { get; set; }

    public bool IsSourceOpen { get; set; }

    public bool IsAcquiring { get; set; }

    public int ImageCount { get; set; }

    public string? DsmPath { get; set; }
}
