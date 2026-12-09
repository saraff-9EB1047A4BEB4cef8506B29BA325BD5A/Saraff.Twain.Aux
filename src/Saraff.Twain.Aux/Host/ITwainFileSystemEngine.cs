using Saraff.Twain.Aux.Contracts;

namespace Saraff.Twain.Aux.Host;

/// <summary>
/// Optional engine capability that exposes the TWAIN <c>DG_CONTROL / DAT_FILESYSTEM</c> interface.
/// </summary>
public interface ITwainFileSystemEngine
{
    bool IsFileSystemSupported();

    string ChangeFileSystemDirectory(string path);

    FileSystemEntryDto? GetFileSystemInfo(string? path);

    FileSystemEntryDto? GetFirstFile();

    FileSystemEntryDto? GetNextFile();

    void CloseFileSystemContext();

    FileSystemEntryDto[] GetFileSystemEntries();

    FileSystemEntryDto[] GetFileSystemCameras();
}
