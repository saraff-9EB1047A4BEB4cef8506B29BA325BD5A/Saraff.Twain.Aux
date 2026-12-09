using System.Threading;
using System.Threading.Tasks;

namespace Saraff.Twain.Aux.Contracts;

public enum FileSystemEntryType
{
    Camera = 0,
    CameraTop = 1,
    CameraBottom = 2,
    CameraPreview = 3,
    Domain = 4,
    Host = 5,
    Directory = 6,
    Image = 7,
    Unknown = 8
}

public sealed class FileSystemEntryDto
{
    public string Path { get; set; } = string.Empty;

    public FileSystemEntryType FileType { get; set; }

    public bool IsCamera { get; set; }

    public uint Size { get; set; }

    public uint FreeSpace { get; set; }

    public int NewImageSize { get; set; }

    public uint NumberOfFiles { get; set; }

    public uint NumberOfSnippets { get; set; }

    public uint DeviceGroupMask { get; set; }

    public string CreateTimeDate { get; set; } = string.Empty;

    public string ModifiedTimeDate { get; set; } = string.Empty;
}

public sealed class ChangeFileSystemDirectoryRequest
{
    public string Path { get; set; } = string.Empty;
}

public sealed class GetFileSystemInfoRequest
{
    public string? Path { get; set; }
}

public interface ITwainFileSystemHost
{
    Task<bool> IsFileSystemSupportedAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task<string> ChangeFileSystemDirectoryAsync(
        ChangeFileSystemDirectoryRequest request,
        CancellationToken cancellationToken);

    Task<FileSystemEntryDto?> GetFileSystemInfoAsync(
        GetFileSystemInfoRequest request,
        CancellationToken cancellationToken);

    Task<FileSystemEntryDto?> GetFirstFileAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task<FileSystemEntryDto?> GetNextFileAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task CloseFileSystemContextAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task<FileSystemEntryDto[]> GetFileSystemEntriesAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task<FileSystemEntryDto[]> GetFileSystemCamerasAsync(EmptyRequest request, CancellationToken cancellationToken);
}
