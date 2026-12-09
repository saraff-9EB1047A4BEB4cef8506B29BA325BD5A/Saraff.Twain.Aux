using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Host;
using Saraff.Twain.Aux.Threading;

namespace Saraff.Twain.Aux.Tests;

internal class FakeTwainEngine : ITwainEngine, ITwainFileSystemEngine
{
    protected readonly ITwainClientCallbacks _callbacks;
    protected readonly StaDispatcher _dispatcher;
    private readonly FileSystemEntryDto[] _fileSystemEntries =
    {
        new FileSystemEntryDto
        {
            Path = "/camera",
            FileType = FileSystemEntryType.Camera,
            IsCamera = true,
            DeviceGroupMask = 1
        },
        new FileSystemEntryDto
        {
            Path = "/image",
            FileType = FileSystemEntryType.Image
        }
    };

    private bool _dsmOpen;
    private bool _sourceOpen;
    private int _fileSystemIndex;

    public FakeTwainEngine(ITwainClientCallbacks callbacks, StaDispatcher dispatcher)
    {
        this._callbacks = callbacks;
        this._dispatcher = dispatcher;
    }

    public bool AllCallsWereOnDispatcherThread { get; private set; } = true;

    public int AcquireCount { get; private set; }

    public bool SupportsFileSystem { get; set; } = true;

    public int FileSystemCloseCount { get; private set; }

    public bool FileSystemContextActive { get; private set; }

    public string FileSystemDirectory { get; private set; } = "/";

    public string? DsmPath { get; set; }

    public HostInfo GetHostInfo()
    {
        this.CheckThread();
        return new HostInfo
        {
            ProtocolVersion = AuxProtocol.Version,
            AuxVersion = "2.1.0-test",
            TwainPackageVersion = "1.1.0",
            TwainAssemblyVersion = "1.1.0.0",
            Bitness = IntPtr.Size == 8 ? "x64" : "x86",
            DsmPath = this.DsmPath,
            Features = AuxFeatures.NativeTransfer | AuxFeatures.MemoryTransfer | AuxFeatures.MemoryTiff | AuxFeatures.MemoryMultipageTiff | AuxFeatures.FileTransfer | AuxFeatures.MemFile | AuxFeatures.DeviceEvent | AuxFeatures.DsmPath |
                (this.SupportsFileSystem ? AuxFeatures.FileSystem : AuxFeatures.None)
        };
    }

    public void OpenDsm()
    {
        this.CheckThread();
        this._dsmOpen = true;
    }

    public void CloseDsm()
    {
        this.CheckThread();
        this._dsmOpen = false;
        this._sourceOpen = false;
    }

    public SourceInfo[] GetSources()
    {
        this.CheckThread();
        return new[]
        {
            new SourceInfo { Index = 0, ProductName = "Fake Scanner 1", IsTwain2Compatible = true },
            new SourceInfo { Index = 1, ProductName = "Fake Scanner 2", IsTwain2Compatible = false }
        };
    }

    public int GetDefaultSource()
    {
        this.CheckThread();
        return 0;
    }

    public void SetDefaultSource(int index)
    {
        this.CheckThread();
    }

    public bool SelectSource()
    {
        this.CheckThread();
        return true;
    }

    public bool OpenDataSource()
    {
        this.CheckThread();
        this._sourceOpen = true;
        return true;
    }

    public bool CloseDataSource()
    {
        this.CheckThread();
        this._sourceOpen = false;
        return true;
    }

    public CapabilityValue GetCapability(CapabilityRequest request)
    {
        this.CheckThread();
        return new CapabilityValue { Kind = CapabilityValueKind.Int, IntValue = 42 };
    }

    public void SetCapability(SetCapabilityRequest request)
    {
        this.CheckThread();
    }

    public void ResetCapability(string name)
    {
        this.CheckThread();
    }

    public void ResetAllCapabilities()
    {
        this.CheckThread();
    }

    public int IsCapabilitySupported(string name)
    {
        this.CheckThread();
        return 3;
    }

    public virtual void Acquire(AcquireRequest request)
    {
        this.CheckThread();
        this.AcquireCount++;
    }

    public void CancelAcquire()
    {
        this.CheckThread();
    }

    public ImageInfoDto GetImageInfo()
    {
        this.CheckThread();
        return new ImageInfoDto { Width = 100, Length = 200, BitsPerPixel = 24 };
    }

    public ExtImageInfoDto[] GetExtImageInfo()
    {
        this.CheckThread();
        return Array.Empty<ExtImageInfoDto>();
    }

    public string GetSourceProductName(int index)
    {
        this.CheckThread();
        return "Fake Scanner " + index;
    }

    public SourceIdentityDto GetSourceIdentity(int index)
    {
        this.CheckThread();
        return new SourceIdentityDto { Id = (uint)index, ProductName = "Fake Scanner " + index };
    }

    public bool GetIsSourceTwain2Compatible(int index)
    {
        this.CheckThread();
        return index == 0;
    }

    public byte[] GetImageBytes(int index)
    {
        this.CheckThread();
        return new byte[] { 1, 2, 3, 4 };
    }

    public FileInfoDto GetImageFile(int index)
    {
        this.CheckThread();
        return new FileInfoDto { FileName = "fake.tif", Format = "Tiff", Size = 4 };
    }

    public ColorPaletteDto GetPalette()
    {
        this.CheckThread();
        return new ColorPaletteDto { Entries = new[] { 1, 2, 3 } };
    }

    public ColorPaletteDto GetDefaultPalette()
    {
        this.CheckThread();
        return new ColorPaletteDto { Entries = new[] { 4, 5, 6 } };
    }

    public void SetPalette(ColorPaletteDto palette)
    {
        this.CheckThread();
    }

    public void ResetPalette(ColorPaletteDto palette)
    {
        this.CheckThread();
    }

    public HostState GetState()
    {
        this.CheckThread();
        return new HostState
        {
            IsDsmOpen = this._dsmOpen,
            IsSourceOpen = this._sourceOpen,
            IsAcquiring = false,
            ImageCount = 0,
            DsmPath = this.DsmPath
        };
    }

    public bool IsFileSystemSupported()
    {
        this.CheckThread();
        return this.SupportsFileSystem;
    }

    public string ChangeFileSystemDirectory(string path)
    {
        this.CheckThread();
        this.FileSystemDirectory = path;
        return path;
    }

    public FileSystemEntryDto? GetFileSystemInfo(string? path)
    {
        this.CheckThread();
        if (string.IsNullOrEmpty(path))
        {
            if (!this.FileSystemContextActive || this._fileSystemEntries.Length == 0)
            {
                throw new InvalidOperationException("No active file system context.");
            }

            return this._fileSystemEntries[Math.Min(this._fileSystemIndex, this._fileSystemEntries.Length - 1)];
        }

        return new FileSystemEntryDto
        {
            Path = path!,
            FileType = FileSystemEntryType.Camera,
            IsCamera = true,
            DeviceGroupMask = 1
        };
    }

    public FileSystemEntryDto? GetFirstFile()
    {
        this.CheckThread();
        if (this._fileSystemEntries.Length == 0)
        {
            this.FileSystemContextActive = false;
            return null;
        }

        this._fileSystemIndex = 0;
        this.FileSystemContextActive = true;
        return this._fileSystemEntries[0];
    }

    public FileSystemEntryDto? GetNextFile()
    {
        this.CheckThread();
        if (!this.FileSystemContextActive)
        {
            throw new InvalidOperationException("No active file system context.");
        }

        this._fileSystemIndex++;
        if (this._fileSystemIndex >= this._fileSystemEntries.Length)
        {
            return null;
        }

        return this._fileSystemEntries[this._fileSystemIndex];
    }

    public void CloseFileSystemContext()
    {
        this.CheckThread();
        if (this.FileSystemContextActive)
        {
            this.FileSystemCloseCount++;
            this.FileSystemContextActive = false;
        }
    }

    public FileSystemEntryDto[] GetFileSystemEntries()
    {
        this.CheckThread();
        this.FileSystemContextActive = false;
        return this._fileSystemEntries.ToArray();
    }

    public FileSystemEntryDto[] GetFileSystemCameras()
    {
        this.CheckThread();
        this.FileSystemContextActive = false;
        return this._fileSystemEntries.Where(entry => entry.IsCamera).ToArray();
    }

    protected void CheckThread()
    {
        if (!this._dispatcher.IsCurrent)
        {
            this.AllCallsWereOnDispatcherThread = false;
            throw new InvalidOperationException("Fake TWAIN engine called from a non-STA thread.");
        }
    }
}
