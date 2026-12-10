using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows.Forms;
using Saraff.Tiff.Core;
using Saraff.Twain;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Host;
using Saraff.Twain.Aux.Threading;
using Saraff.Twain.Aux.Transfers;
using TwEnumeration = Saraff.Twain.Twain32.Enumeration;
using TwRange = Saraff.Twain.Twain32.Range;

namespace Saraff.Twain.Aux.Host;

/// <summary>
/// Real TWAIN engine. All members must be invoked on the STA dispatcher thread.
/// </summary>
public sealed class Twain32Engine : ITwainEngine, ITwainFileSystemEngine, IDisposable
{
    private readonly Twain32 _twain;
    private readonly HostOptions _options;
    private readonly TransferSession _transfer;
    private readonly ITwainClientCallbacks _callbacks;
    private readonly StaDispatcher _dispatcher;
    private readonly ITiffCompressionService _compressionService;
    private bool _dsmOpen;
    private bool _sourceOpen;
    private volatile bool _cancelRequested;
    private bool _abort;
    private int _imageIndex;
    private int _chunkIndex;
    private ImageInfoDto? _lastImageInfo;
    private ExtImageInfoDto[] _lastExtImageInfo = Array.Empty<ExtImageInfoDto>();
    private NativeWindow? _parentWindow;
    private Form? _hostForm;
    private FileTransferPolicy? _filePolicy;
    private TransferMode _currentMode;
    private MemoryTiffAccumulator? _memoryTiff;
    private NativeSinkDto? _memoryTiffSink;
    private long _maxTiffBytes;
    private bool _memoryTiffErrorNotified;
    private TiffCompression _tiffCompression = TiffCompression.NONE;
    private string _tiffCompressionName = TiffCompression.NONE.ToString();
    private MemoryMultipageTiffAccumulator? _multipageTiff;
    private NativeSinkDto? _multipageTiffSink;
    private List<MemChunkDto>? _multipagePageChunks;
    private ImageInfoDto? _multipagePageInfo;
    private ColorPaletteDto? _multipagePagePalette;
    private long _multipagePageBytes;
    private int _multipagePageCount;
    private string? _multipageError;
    private int _disposed;

    public Twain32Engine(
        Twain32 twain,
        HostOptions options,
        TransferSession transfer,
        ITwainClientCallbacks callbacks,
        StaDispatcher dispatcher,
        ITiffCompressionService compressionService)
    {
        this._twain = twain ?? throw new ArgumentNullException(nameof(twain));
        this._options = options ?? throw new ArgumentNullException(nameof(options));
        this._transfer = transfer ?? throw new ArgumentNullException(nameof(transfer));
        this._callbacks = callbacks ?? throw new ArgumentNullException(nameof(callbacks));
        this._dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        this._compressionService = compressionService ?? throw new ArgumentNullException(nameof(compressionService));

        if (!string.IsNullOrWhiteSpace(options.DsmPath))
        {
            this._twain.DsmPath = options.DsmPath!;
        }

        this._twain.TwainStateChanged += this.OnTwainStateChanged;
        this._twain.XferDone += this.OnXferDone;
        this._twain.EndXfer += this.OnEndXfer;
        this._twain.SetupMemXferEvent += this.OnSetupMemXfer;
        this._twain.MemXferEvent += this.OnMemXfer;
        this._twain.SetupFileXferEvent += this.OnSetupFileXfer;
        this._twain.FileXferEvent += this.OnFileXfer;
        this._twain.AcquireCompleted += this.OnAcquireCompleted;
        this._twain.AcquireError += this.OnAcquireError;
        this._twain.DeviceEvent += this.OnDeviceEvent;
    }

    public string? DsmPath
    {
        get => this._twain.DsmPath;
        set => this._twain.DsmPath = value!;
    }

    public HostInfo GetHostInfo()
    {
        string? sid = null;
        try
        {
            sid = WindowsIdentity.GetCurrent().User?.Value;
        }
        catch
        {
        }

        return new HostInfo
        {
            ProtocolVersion = AuxProtocol.Version,
            AuxVersion = typeof(Twain32Engine).Assembly.GetName().Version?.ToString() ?? "2.1.0",
            TwainPackageVersion = this._options.TwainPackageVersion,
            TwainAssemblyVersion = typeof(Twain32).Assembly.GetName().Version?.ToString() ?? string.Empty,
            Bitness = IntPtr.Size == 8 ? "x64" : "x86",
            UserSid = sid,
            DsmPath = this._twain.DsmPath,
            Features = AuxFeatures.NativeTransfer | AuxFeatures.MemoryTransfer | AuxFeatures.MemoryTiff | AuxFeatures.MemoryMultipageTiff | AuxFeatures.FileTransfer | AuxFeatures.MemFile | AuxFeatures.DeviceEvent | AuxFeatures.DsmPath | AuxFeatures.TiffCompression | AuxFeatures.FileSystem,
            TiffCompressions = this._compressionService.GetSupported().ToArray()
        };
    }

    public void OpenDsm()
    {
        this._dsmOpen = this._twain.OpenDSM();
    }

    public void CloseDsm()
    {
        this.TryCloseFileSystemContext();
        this._twain.CloseDSM();
        this._dsmOpen = false;
        this._sourceOpen = false;
    }

    public SourceInfo[] GetSources()
    {
        var count = this._twain.SourcesCount;
        var result = new SourceInfo[count];
        for (var index = 0; index < count; index++)
        {
            result[index] = new SourceInfo
            {
                Index = index,
                ProductName = this.GetSourceProductName(index),
                IsTwain2Compatible = this.GetIsSourceTwain2Compatible(index),
                Identity = this.GetSourceIdentity(index)
            };
        }

        return result;
    }

    public int GetDefaultSource() => this._twain.GetDefaultSource();

    public void SetDefaultSource(int index)
    {
        // OpenDataSource opens the identity stored in Twain32.SourceIndex. The DSM
        // MSG_SET only changes the persistent default and does not update that field.
        this._twain.SourceIndex = index;
        try
        {
            this._twain.SetDefaultSource(index);
        }
        catch (TwainException)
        {
            // Some DSMs do not allow changing the persistent default source.
        }
    }

    public bool SelectSource() => this._twain.SelectSource();

    public bool OpenDataSource()
    {
        this._sourceOpen = this._twain.OpenDataSource();
        return this._sourceOpen;
    }

    public bool CloseDataSource()
    {
        this.TryCloseFileSystemContext();
        var result = this._twain.CloseDataSource();
        this._sourceOpen = false;
        return result;
    }

    public CapabilityValue GetCapability(CapabilityRequest request)
    {
        var capability = CapabilityValueMapper.ParseName(request.Name);
        switch (request.Operation)
        {
            case CapabilityOperation.Get:
                return CapabilityValueMapper.ToDto(this._twain.GetCap(capability));
            case CapabilityOperation.GetCurrent:
                return CapabilityValueMapper.ToDto(this._twain.GetCurrentCap(capability));
            case CapabilityOperation.GetDefault:
                return CapabilityValueMapper.ToDto(this._twain.GetDefaultCap(capability));
            case CapabilityOperation.IsSupported:
                return new CapabilityValue { Kind = CapabilityValueKind.Int, IntValue = (int)this._twain.IsCapSupported(capability) };
            case CapabilityOperation.Reset:
                this._twain.ResetCap(capability);
                return new CapabilityValue { Kind = CapabilityValueKind.Null };
            case CapabilityOperation.ResetAll:
                this._twain.ResetAllCap();
                return new CapabilityValue { Kind = CapabilityValueKind.Null };
            default:
                throw new NotSupportedException("Operation " + request.Operation + " is not a get operation.");
        }
    }

    public void SetCapability(SetCapabilityRequest request)
    {
        var capability = CapabilityValueMapper.ParseName(request.Name);
        var expectedType = CapabilityValueMapper.GetExpectedType(this._twain.Capabilities, request.Name);
        var value = CapabilityValueMapper.FromDto(request.Value, expectedType);

        if (value is TwRange range)
        {
            if (request.Operation == CapabilityOperation.SetConstraint)
            {
                this._twain.SetConstraintCap(capability, range);
            }
            else
            {
                this._twain.SetCap(capability, range);
            }

            return;
        }

        if (value is Array array)
        {
            var values = new object[array.Length];
            for (var index = 0; index < array.Length; index++)
            {
                values[index] = array.GetValue(index)!;
            }

            if (request.Operation == CapabilityOperation.SetConstraint)
            {
                this._twain.SetConstraintCap(capability, values);
            }
            else
            {
                this._twain.SetCap(capability, values);
            }

            return;
        }

        if (value is null)
        {
            throw new ArgumentException("Capability value is required.", nameof(request));
        }

        if (request.Operation == CapabilityOperation.SetConstraint)
        {
            this._twain.SetConstraintCap(capability, value);
        }
        else
        {
            this._twain.SetCap(capability, value);
        }
    }

    public void ResetCapability(string name) => this._twain.ResetCap(CapabilityValueMapper.ParseName(name));

    public void ResetAllCapabilities() => this._twain.ResetAllCap();

    public int IsCapabilitySupported(string name) => (int)this._twain.IsCapSupported(CapabilityValueMapper.ParseName(name));

    public void Acquire(AcquireRequest request)
    {
        this._currentMode = request.Mode;
        this._tiffCompression = (request.Mode == TransferMode.MemoryTiff || request.Mode == TransferMode.MemoryMultipageTiff)
            ? this._compressionService.Resolve(request.Transfer?.TiffCompression, out this._tiffCompressionName)
            : TiffCompression.NONE;
        if (request.Mode != TransferMode.MemoryTiff && request.Mode != TransferMode.MemoryMultipageTiff)
        {
            this._tiffCompressionName = TiffCompression.NONE.ToString();
        }

        this._maxTiffBytes = request.Transfer?.MaxTiffBytes ?? this._options.MaxNativeImageBytes;
        this._memoryTiff = null;
        this._memoryTiffSink = null;
        this._memoryTiffErrorNotified = false;
        this.CleanupMultipageTiff();
        this._transfer.Format = request.Transfer?.NativeFormat ?? this._options.NativeFormat;
        this._transfer.Reset();
        this._cancelRequested = false;
        this._abort = false;
        this._imageIndex = 0;
        this._chunkIndex = 0;
        this._lastImageInfo = null;
        this._lastExtImageInfo = Array.Empty<ExtImageInfoDto>();

        this._twain.DisableAfterAcquire = request.DisableAfterAcquire;
        this._twain.ShowUI = request.ShowUI;
        this.ApplyParentWindow(request.ParentWindow);
        this._filePolicy?.Cleanup();
        this._filePolicy = new FileTransferPolicy(
            request.Transfer?.TransferDirectory,
            this._options.TransferDirectory,
            request.Transfer?.ClientUserSid);

        this.TryCloseFileSystemContext();

        if (request.Mode != TransferMode.Auto)
        {
            this._twain.SetCap(TwCap.IXferMech, ToTwSx(request.Mode));
        }

        try
        {
            this._twain.Acquire();
        }
        catch (Exception exception)
        {
            this.InvokeCallback(
                this._callbacks.OnAcquireErrorAsync(new AcquireErrorDto
                {
                    Error = new TwainErrorDto { Type = exception.GetType().FullName ?? "Exception", Message = exception.Message }
                }),
                Task.CompletedTask);
            throw;
        }
        finally
        {
            this._transfer.Complete();
            this.CleanupMemoryTiff();
        }
    }

    public void CancelAcquire()
    {
        this._cancelRequested = true;
    }

    public ImageInfoDto GetImageInfo() => this._lastImageInfo ?? new ImageInfoDto();

    public ExtImageInfoDto[] GetExtImageInfo() => this._lastExtImageInfo;

    public string GetSourceProductName(int index) => this._twain.GetSourceProductName(index);

    public SourceIdentityDto GetSourceIdentity(int index)
    {
        var identity = this._twain.GetSourceIdentity(index);
        return new SourceIdentityDto
        {
            Version = identity.Version?.Major ?? 0,
            ProtocolMajor = identity.ProtocolVersion?.Major ?? 0,
            ProtocolMinor = identity.ProtocolVersion?.Minor ?? 0,
            Manufacturer = identity.Manufacturer,
            Family = identity.Family,
            ProductFamily = identity.Family,
            ProductName = identity.Name
        };
    }

    public bool GetIsSourceTwain2Compatible(int index) => this._twain.GetIsSourceTwain2Compatible(index);

    public byte[] GetImageBytes(int index)
    {
        if (this._transfer.LastNativeBytes is not null)
        {
            return this._transfer.LastNativeBytes;
        }

        if (this._transfer.LastTransferUsedPipe || this._twain.ImageCount <= index)
        {
            return Array.Empty<byte>();
        }

        try
        {
            using var image = this._twain.GetImage(index);
            using var stream = new MemoryStream();
            image.Save(stream, image.RawFormat);
            return stream.ToArray();
        }
        catch (Exception exception)
        {
            Trace.TraceError("Saraff.Twain.Aux: GetImageBytes failed: " + exception);
            return Array.Empty<byte>();
        }
    }

    public FileInfoDto GetImageFile(int index)
        => this._transfer.LastFile ?? throw new NotSupportedException("The current transfer did not produce a file.");

    public ColorPaletteDto GetPalette()
    {
        var palette = this._twain.Palette.Get() ?? this._twain.Palette.GetDefault();
        if (palette is null)
        {
            throw new InvalidOperationException("The data source does not provide a palette.");
        }

        return new ColorPaletteDto { Entries = palette.Colors.Select(color => color.ToArgb()).ToArray() };
    }

    public ColorPaletteDto GetDefaultPalette()
    {
        var palette = this._twain.Palette.GetDefault();
        return new ColorPaletteDto { Entries = palette.Colors.Select(color => color.ToArgb()).ToArray() };
    }

    public void SetPalette(ColorPaletteDto palette)
    {
        var current = this._twain.Palette.Get() ?? this._twain.Palette.GetDefault();
        if (current is null)
        {
            throw new InvalidOperationException("The data source does not provide a palette.");
        }

        var colors = current.Colors;
        var count = Math.Min(colors.Length, palette.Entries.Length);
        for (var index = 0; index < count; index++)
        {
            colors[index] = Color.FromArgb(palette.Entries[index]);
        }

        this._twain.Palette.Set(current);
    }

    public void ResetPalette(ColorPaletteDto palette)
    {
        var current = this._twain.Palette.Get() ?? this._twain.Palette.GetDefault();
        if (current is null)
        {
            throw new InvalidOperationException("The data source does not provide a palette.");
        }

        this._twain.Palette.Reset(current);
    }

    public HostState GetState() => new HostState
    {
        IsDsmOpen = this._dsmOpen,
        IsSourceOpen = this._sourceOpen,
        IsAcquiring = false,
        ImageCount = this._twain.ImageCount,
        DsmPath = this._twain.DsmPath
    };

    public bool IsFileSystemSupported() => this._twain.FileSystem.IsSupported;

    public string ChangeFileSystemDirectory(string path)
    {
        if (path is null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        return this._twain.FileSystem.ChangeDirectory(path);
    }

    public FileSystemEntryDto? GetFileSystemInfo(string? path)
    {
        var entry = this._twain.FileSystem.GetInfo(path);
        return MapFileSystemEntry(entry);
    }

    public FileSystemEntryDto? GetFirstFile()
    {
        var entry = this._twain.FileSystem.GetFirstFile();
        return entry is null ? null : MapFileSystemEntry(entry);
    }

    public FileSystemEntryDto? GetNextFile()
    {
        var entry = this._twain.FileSystem.GetNextFile();
        return entry is null ? null : MapFileSystemEntry(entry);
    }

    public void CloseFileSystemContext() => this._twain.FileSystem.CloseContext();

    public FileSystemEntryDto[] GetFileSystemEntries()
        => this._twain.FileSystem.GetEntries().Select(MapFileSystemEntry).ToArray();

    public FileSystemEntryDto[] GetFileSystemCameras()
        => this._twain.FileSystem.GetCameras().Select(MapFileSystemEntry).ToArray();

    public void Dispose()
    {
        if (Interlocked.Increment(ref this._disposed) != 1)
        {
            return;
        }

        this.TryCloseFileSystemContext();
        this._twain.TwainStateChanged -= this.OnTwainStateChanged;
        this._twain.XferDone -= this.OnXferDone;
        this._twain.EndXfer -= this.OnEndXfer;
        this._twain.SetupMemXferEvent -= this.OnSetupMemXfer;
        this._twain.MemXferEvent -= this.OnMemXfer;
        this._twain.SetupFileXferEvent -= this.OnSetupFileXfer;
        this._twain.FileXferEvent -= this.OnFileXfer;
        this._twain.AcquireCompleted -= this.OnAcquireCompleted;
        this._twain.AcquireError -= this.OnAcquireError;
        this._twain.DeviceEvent -= this.OnDeviceEvent;
        this.CleanupMemoryTiff();
        this.CleanupMultipageTiff();
        this._filePolicy?.Cleanup();
        this._filePolicy = null;
        this._parentWindow?.ReleaseHandle();
        this._parentWindow = null;
        if (this._hostForm is not null)
        {
            try
            {
                if (this._hostForm.InvokeRequired)
                {
                    this._hostForm.BeginInvoke((Action)(() => this._hostForm.Close()));
                }
                else
                {
                    this._hostForm.Close();
                }
            }
            catch
            {
            }

            this._hostForm = null;
        }
    }

    private void ApplyParentWindow(ParentWindowDto? parentWindow)
    {
        if (parentWindow is null || parentWindow.Mode == ParentWindowMode.Host)
        {
            if (this._hostForm is null)
            {
                this._hostForm = new Form
                {
                    ShowInTaskbar = false,
                    FormBorderStyle = FormBorderStyle.None,
                    StartPosition = FormStartPosition.Manual,
                    Location = new Point(-32000, -32000),
                    Size = new Size(1, 1),
                    Text = "Saraff.Twain.Aux host"
                };
                this._hostForm.Show();
            }

            this._twain.Parent = this._hostForm;
            return;
        }

        if (parentWindow.Mode == ParentWindowMode.Desktop)
        {
            this._twain.Parent = null;
            return;
        }

        if (parentWindow.Mode == ParentWindowMode.Handle && parentWindow.Handle != 0)
        {
            this._parentWindow?.ReleaseHandle();
            this._parentWindow = NativeWindow.FromHandle(new IntPtr(parentWindow.Handle));
            this._twain.Parent = this._parentWindow;
        }
    }

    private static TwSX ToTwSx(TransferMode mode) => mode switch
    {
        TransferMode.Native => TwSX.Native,
        TransferMode.Memory => TwSX.Memory,
        TransferMode.MemoryTiff => TwSX.Memory,
        TransferMode.MemoryMultipageTiff => TwSX.Memory,
        TransferMode.MemFile => TwSX.MemFile,
        TransferMode.File => TwSX.File,
        _ => TwSX.Native
    };

    private void OnXferDone(object? sender, Twain32.XferDoneEventArgs e)
    {
        var index = this._imageIndex;
        this._lastImageInfo = MapImageInfo(e.GetImageInfo());
        try
        {
            this._lastExtImageInfo = MapExtImageInfo(e.GetExtImageInfo());
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("Saraff.Twain.Aux: extended image info is not available: " + exception.Message);
            this._lastExtImageInfo = Array.Empty<ExtImageInfoDto>();
        }

        var reply = this.InvokeCallback(
            this._callbacks.OnXferDoneAsync(new XferDoneDto
            {
                ImageIndex = index,
                ImageInfo = this._lastImageInfo,
                ExtImageInfo = this._lastExtImageInfo
            }),
            new XferDoneReply { Cancel = true }) ?? new XferDoneReply { Cancel = true };

        if (this._currentMode == TransferMode.MemoryMultipageTiff)
        {
            if (reply.Cancel || this._abort || this._cancelRequested)
            {
                this._multipageError = "MemXfer multi-page TIFF was cancelled.";
                e.Cancel = true;
                return;
            }

            if (this._multipageTiff is null || this._multipagePageChunks is null ||
                this._multipagePageInfo is null)
            {
                this._multipageError = "MemXfer multi-page TIFF page state is incomplete.";
                e.Cancel = true;
                return;
            }

            try
            {
                this._multipageTiff.AddPage(
                    this._multipagePageInfo,
                    this._multipagePagePalette,
                    this._multipagePageChunks);
                this._multipagePageCount++;
                this._multipagePageChunks = null;
                this._multipagePageInfo = null;
                this._multipagePagePalette = null;
                this._multipagePageBytes = 0;
                e.Cancel = false;
                this._imageIndex++;
            }
            catch (Exception exception)
            {
                this._multipageError = exception.Message;
                this.NotifyMemoryTiffError(exception.Message);
                e.Cancel = true;
            }

            return;
        }

        if (this._currentMode == TransferMode.MemoryTiff)
        {
            if (reply.Cancel || this._abort || this._cancelRequested)
            {
                e.Cancel = true;
                this.CleanupMemoryTiff();
                return;
            }

            var accumulator = this._memoryTiff;
            var sink = this._memoryTiffSink;
            if (accumulator is null || sink is null)
            {
                this.NotifyMemoryTiffError("MemXfer TIFF state is incomplete.");
                e.Cancel = true;
                this.CleanupMemoryTiff();
                return;
            }

            var tiff = accumulator.BuildTiff(out var error);
            if (tiff is null)
            {
                this.NotifyMemoryTiffCompleted(index, null, error ?? "MemXfer TIFF assembly failed.");
                e.Cancel = true;
                this.CleanupMemoryTiff();
                return;
            }

            try
            {
                NativePipeClientWriter.Write(sink, tiff);
            }
            catch (Exception exception)
            {
                this.NotifyMemoryTiffCompleted(index, null, "MemXfer TIFF pipe write failed: " + exception.Message);
                e.Cancel = true;
                this.CleanupMemoryTiff();
                return;
            }

            this.NotifyMemoryTiffCompleted(index, tiff.Length, null);
            e.Cancel = false;
            this.CleanupMemoryTiff();
            this._imageIndex++;
            return;
        }

        if (!reply.Cancel && !this._abort && !this._cancelRequested && reply.NativeSink is not null)
        {
            this._transfer.PendingSink = reply.NativeSink;
        }
        else
        {
            this._transfer.PendingSink = null;
        }

        e.Cancel = reply.Cancel || this._abort || this._cancelRequested;
        this._imageIndex++;
    }

    private void OnEndXfer(object? sender, Twain32.EndXferEventArgs e)
    {
        this._transfer.Complete();
        var reply = this.InvokeCallback(
            this._callbacks.OnEndXferAsync(new EndXferDto
            {
                ImageIndex = Math.Max(0, this._imageIndex - 1),
                Format = this._transfer.Format,
                ByteCount = this._transfer.BytesWritten
            }),
            new EventReply()) ?? new EventReply();
        e.Cancel = reply.Cancel || this._abort || this._cancelRequested;
    }

    private void OnSetupMemXfer(object? sender, Twain32.SetupMemXferEventArgs e)
    {
        var info = MapImageInfo(e.ImageInfo);
        var palette = this.TryGetPalette();
        var reply = this.InvokeCallback(
            this._callbacks.OnSetupMemXferAsync(new SetupMemXferDto
            {
                ImageIndex = this._imageIndex,
                ImageInfo = info,
                BufferSize = e.BufferSize,
                Palette = palette
            }),
            new SetupMemXferReply { Cancel = this._cancelRequested }) ?? new SetupMemXferReply { Cancel = this._cancelRequested };

        if (this._currentMode == TransferMode.MemoryMultipageTiff)
        {
            if (reply.Cancel || this._abort || this._cancelRequested)
            {
                e.Cancel = true;
                this.CleanupMultipageTiff();
                return;
            }

            if (this._multipageTiff is null)
            {
                if (reply.NativeSink is null)
                {
                    this.NotifyMemoryTiffError("MemXfer multi-page TIFF sink was not provided by the client.");
                    e.Cancel = true;
                    this.CleanupMultipageTiff();
                    return;
                }

                try
                {
                    this._multipageTiff = new MemoryMultipageTiffAccumulator(this._maxTiffBytes, this._tiffCompression, this._compressionService);
                    this._multipageTiffSink = reply.NativeSink;
                }
                catch (Exception exception)
                {
                    this.NotifyMemoryTiffError(exception.Message);
                    e.Cancel = true;
                    this.CleanupMultipageTiff();
                    return;
                }
            }
            else if (reply.NativeSink is not null)
            {
                this._multipageTiffSink = reply.NativeSink;
            }

            this._multipagePageInfo = info;
            this._multipagePagePalette = palette;
            this._multipagePageChunks = new List<MemChunkDto>();
            this._multipagePageBytes = 0;
            e.Cancel = false;
            return;
        }

        if (this._currentMode == TransferMode.MemoryTiff)
        {
            if (reply.Cancel || this._abort || this._cancelRequested)
            {
                e.Cancel = true;
                this.CleanupMemoryTiff();
                return;
            }

            if (reply.NativeSink is null)
            {
                this.NotifyMemoryTiffError("MemXfer TIFF sink was not provided by the client.");
                e.Cancel = true;
                this.CleanupMemoryTiff();
                return;
            }

            try
            {
                this._memoryTiff = new MemoryTiffAccumulator(info, palette, this._maxTiffBytes, this._tiffCompression, this._compressionService);
                this._memoryTiffSink = reply.NativeSink;
                e.Cancel = false;
            }
            catch (Exception exception)
            {
                this.NotifyMemoryTiffError(exception.Message);
                e.Cancel = true;
                this.CleanupMemoryTiff();
            }

            return;
        }

        e.Cancel = reply.Cancel || this._abort || this._cancelRequested;
    }

    private void OnMemXfer(object? sender, Twain32.MemXferEventArgs e)
    {
        var chunk = e.ImageMemXfer;
        var dto = new MemChunkDto
        {
            ImageIndex = this._imageIndex,
            ChunkIndex = this._chunkIndex++,
            XOffset = chunk.XOffset,
            YOffset = chunk.YOffset,
            Columns = chunk.Columns,
            Rows = chunk.Rows,
            BytesPerRow = chunk.BytesPerRow,
            Compression = (int)chunk.Compression,
            Data = chunk.ImageData
        };

        if (this._currentMode == TransferMode.MemoryMultipageTiff)
        {
            if (this._multipageTiff is null || this._multipagePageChunks is null ||
                this._abort || this._cancelRequested)
            {
                e.Cancel = true;
                return;
            }

            this._multipagePageBytes += dto.Data.Length;
            if (this._multipagePageBytes > this._maxTiffBytes)
            {
                this.NotifyMemoryTiffError("MemXfer multi-page TIFF exceeds the configured size limit.");
                this._multipageError = "MemXfer multi-page TIFF exceeds the configured size limit.";
                e.Cancel = true;
                return;
            }

            this._multipagePageChunks.Add(dto);
            e.Cancel = false;
            return;
        }

        if (this._currentMode == TransferMode.MemoryTiff)
        {
            if (this._memoryTiff is null || this._abort || this._cancelRequested)
            {
                e.Cancel = true;
                return;
            }

            if (!this._memoryTiff.Add(dto))
            {
                this.NotifyMemoryTiffError("MemXfer TIFF exceeds the configured size limit.");
                e.Cancel = true;
                this.CleanupMemoryTiff();
                return;
            }

            e.Cancel = false;
            return;
        }

        var reply = this.InvokeCallback(
            this._callbacks.OnMemXferAsync(dto),
            new EventReply { Cancel = this._cancelRequested }) ?? new EventReply { Cancel = this._cancelRequested };
        e.Cancel = reply.Cancel || this._abort || this._cancelRequested;
    }

    private void OnSetupFileXfer(object? sender, Twain32.SetupFileXferEventArgs e)
    {
        var reply = this.InvokeCallback(
            this._callbacks.OnSetupFileXferAsync(new SetupFileXferDto { ImageIndex = this._imageIndex }),
            new SetupFileXferReply { Cancel = this._cancelRequested }) ?? new SetupFileXferReply { Cancel = this._cancelRequested };
        e.Cancel = reply.Cancel || this._abort || this._cancelRequested;
        if (!e.Cancel && !string.IsNullOrWhiteSpace(reply.FileName))
        {
            e.FileName = reply.FileName!;
        }

        if (!e.Cancel && this._filePolicy is not null)
        {
            e.FileName = this._filePolicy.GetFilePath(this._imageIndex, e.FileName, null);
        }
    }

    private void OnFileXfer(object? sender, Twain32.FileXferEventArgs e)
    {
        var file = e.ImageFileXfer;
        this._transfer.LastFile = new FileInfoDto
        {
            FileName = file.FileName ?? string.Empty,
            Format = file.Format.ToString(),
            Size = file.FileName is not null && File.Exists(file.FileName) ? new FileInfo(file.FileName).Length : 0
        };

        var reply = this.InvokeCallback(
            this._callbacks.OnFileXferAsync(new FileXferDto
            {
                ImageIndex = Math.Max(0, this._imageIndex - 1),
                FileName = this._transfer.LastFile.FileName,
                Format = this._transfer.LastFile.Format,
                Size = this._transfer.LastFile.Size
            }),
            new EventReply()) ?? new EventReply();
        e.Cancel = reply.Cancel || this._abort || this._cancelRequested;
    }

    private void OnAcquireCompleted(object? sender, EventArgs e)
    {
        if (this._currentMode == TransferMode.MemoryMultipageTiff)
        {
            this.FinalizeMultipageTiff();
        }

        if (this._memoryTiff is not null)
        {
            this.NotifyMemoryTiffCompleted(
                Math.Max(0, this._imageIndex - 1),
                null,
                "MemXfer TIFF did not complete before AcquireCompleted.");
            this.CleanupMemoryTiff();
        }

        this.InvokeCallback(
            this._callbacks.OnAcquireCompletedAsync(new AcquireCompletedDto { ImageCount = this._twain.ImageCount }),
            Task.CompletedTask);
    }

    private void OnAcquireError(object? sender, Twain32.AcquireErrorEventArgs e)
    {
        var exception = e.Exception;
        this.InvokeCallback(
            this._callbacks.OnAcquireErrorAsync(new AcquireErrorDto
            {
                Error = new TwainErrorDto
                {
                    Type = exception.GetType().FullName ?? "TwainException",
                    Message = exception.Message
                }
            }),
            Task.CompletedTask);
        this.CleanupMemoryTiff();
        this.CleanupMultipageTiff();
    }

    private void NotifyMemoryTiffError(string message)
    {
        if (this._memoryTiffErrorNotified)
        {
            return;
        }

        this._memoryTiffErrorNotified = true;
        Trace.TraceError("Saraff.Twain.Aux: MemXfer TIFF error: " + message);
        this.InvokeCallback(
            this._callbacks.OnAcquireErrorAsync(new AcquireErrorDto
            {
                Error = new TwainErrorDto
                {
                    Type = "MemoryTiff",
                    Message = message
                }
            }),
            Task.CompletedTask);
    }

    private void NotifyMemoryTiffCompleted(int imageIndex, int? byteCount, string? error, int pageCount = 1)
    {
        this.InvokeCallback(
            this._callbacks.OnMemTiffCompletedAsync(new MemTiffCompletedDto
            {
                ImageIndex = imageIndex,
                Format = NativeImageFormat.Tiff,
                ByteCount = byteCount,
                PageCount = Math.Max(1, pageCount),
                TiffCompression = this._tiffCompressionName,
                Error = error
            }),
            Task.CompletedTask);
    }

    private void CleanupMemoryTiff()
    {
        this._memoryTiff = null;
        this._memoryTiffSink = null;
    }

    private void CleanupMultipageTiff()
    {
        this._multipageTiff?.Dispose();
        this._multipageTiff = null;
        this._multipageTiffSink = null;
        this._multipagePageChunks = null;
        this._multipagePageInfo = null;
        this._multipagePagePalette = null;
        this._multipagePageBytes = 0;
        this._multipagePageCount = 0;
        this._multipageError = null;
    }

    private void FinalizeMultipageTiff()
    {
        var accumulator = this._multipageTiff;
        var sink = this._multipageTiffSink;
        if (accumulator is null || sink is null)
        {
            this.NotifyMemoryTiffCompleted(
                Math.Max(0, this._imageIndex - 1),
                null,
                this._multipageError ?? "MemXfer multi-page TIFF was not initialized.");
            this.CleanupMultipageTiff();
            return;
        }

        if (!string.IsNullOrWhiteSpace(this._multipageError))
        {
            this.NotifyMemoryTiffCompleted(
                Math.Max(0, this._imageIndex - 1),
                null,
                this._multipageError);
            this.CleanupMultipageTiff();
            return;
        }

        if (accumulator.PageCount == 0)
        {
            this.NotifyMemoryTiffCompleted(
                Math.Max(0, this._imageIndex - 1),
                null,
                "MemXfer multi-page TIFF contains no pages.");
            this.CleanupMultipageTiff();
            return;
        }

        try
        {
            this.InvokeCallback(
                this._callbacks.OnMemMultipageTiffReadyAsync(new MemTiffReadyDto
                {
                    PageCount = accumulator.PageCount
                }),
                Task.CompletedTask);

            if (this._abort)
            {
                this.NotifyMemoryTiffCompleted(
                    Math.Max(0, this._imageIndex - 1),
                    null,
                    "MemXfer multi-page TIFF was aborted before transfer.");
                this.CleanupMultipageTiff();
                return;
            }

            var tiff = accumulator.Finish(out var error);
            if (tiff is null)
            {
                this.NotifyMemoryTiffCompleted(
                    Math.Max(0, this._imageIndex - 1),
                    null,
                    error ?? "MemXfer multi-page TIFF assembly failed.");
                this.CleanupMultipageTiff();
                return;
            }

            NativePipeClientWriter.Write(sink, tiff);
            this.NotifyMemoryTiffCompleted(
                Math.Max(0, this._imageIndex - 1),
                tiff.Length,
                null,
                accumulator.PageCount);
        }
        catch (Exception exception)
        {
            this.NotifyMemoryTiffCompleted(
                Math.Max(0, this._imageIndex - 1),
                null,
                "MemXfer multi-page TIFF pipe write failed: " + exception.Message);
        }
        finally
        {
            this.CleanupMultipageTiff();
        }
    }

    private void OnTwainStateChanged(object? sender, Twain32.TwainStateEventArgs e)
    {
        this.InvokeCallback(
            this._callbacks.OnTwainStateChangedAsync(new TwainStateDto { Flags = (int)e.TwainState }),
            Task.CompletedTask);
    }

    private void OnDeviceEvent(object? sender, Twain32.DeviceEventEventArgs e)
    {
        this.InvokeCallback(
            this._callbacks.OnDeviceEventAsync(new DeviceEventDto
            {
                Event = (int)e.Event,
                DeviceName = e.DeviceName,
                BatteryMinutes = e.BatteryMinutes,
                BatteryPercentAge = e.BatteryPercentAge,
                PowerSupply = e.PowerSupply,
                XResolution = (long)e.XResolution,
                YResolution = (long)e.YResolution,
                FlashUsed2 = (int)e.FlashUsed2,
                AutomaticCapture = (int)e.AutomaticCapture,
                TimeBeforeFirstCapture = (int)e.TimeBeforeFirstCapture,
                TimeBetweenCaptures = (int)e.TimeBetweenCaptures
            }),
            Task.CompletedTask);
    }

    private T? InvokeCallback<T>(Task<T> task, T? fallback)
    {
        try
        {
            this.RunCallback(task);
            return task.Result;
        }
        catch (Exception exception)
        {
            this._abort = true;
            Trace.TraceError("Saraff.Twain.Aux: client callback failed: " + exception);
            return fallback;
        }
    }

    private void InvokeCallback(Task task, Task completed)
    {
        try
        {
            this.RunCallback(task);
        }
        catch (Exception exception)
        {
            this._abort = true;
            Trace.TraceError("Saraff.Twain.Aux: client callback failed: " + exception);
        }
    }

    private void RunCallback(Task task)
    {
        if (this._dispatcher.IsCurrent)
        {
            this._dispatcher.RunNestedUntil(task);
        }
        else
        {
            task.GetAwaiter().GetResult();
        }
    }

    private ColorPaletteDto? TryGetPalette()
    {
        try
        {
            var palette = this._twain.Palette.Get() ?? this._twain.Palette.GetDefault();
            if (palette is null)
            {
                return null;
            }

            return new ColorPaletteDto { Entries = palette.Colors.Select(color => color.ToArgb()).ToArray() };
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("Saraff.Twain.Aux: palette is not available: " + exception.Message);
            return null;
        }
    }

    private void TryCloseFileSystemContext()
    {
        try
        {
            this._twain.FileSystem.CloseContext();
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("Saraff.Twain.Aux: file system context cleanup failed: " + exception.Message);
        }
    }

    private static FileSystemEntryDto MapFileSystemEntry(TwainFileSystemEntry entry) => new FileSystemEntryDto
    {
        Path = entry.Path,
        FileType = MapFileSystemEntryType(entry.FileType),
        IsCamera = entry.IsCamera,
        Size = entry.Size,
        FreeSpace = entry.FreeSpace,
        NewImageSize = entry.NewImageSize,
        NumberOfFiles = entry.NumberOfFiles,
        NumberOfSnippets = entry.NumberOfSnippets,
        DeviceGroupMask = entry.DeviceGroupMask,
        CreateTimeDate = entry.CreateTimeDate,
        ModifiedTimeDate = entry.ModifiedTimeDate
    };

    private static FileSystemEntryType MapFileSystemEntryType(TwainFileType fileType) => fileType switch
    {
        TwainFileType.Camera => FileSystemEntryType.Camera,
        TwainFileType.CameraTop => FileSystemEntryType.CameraTop,
        TwainFileType.CameraBottom => FileSystemEntryType.CameraBottom,
        TwainFileType.CameraPreview => FileSystemEntryType.CameraPreview,
        TwainFileType.Domain => FileSystemEntryType.Domain,
        TwainFileType.Host => FileSystemEntryType.Host,
        TwainFileType.Directory => FileSystemEntryType.Directory,
        TwainFileType.Image => FileSystemEntryType.Image,
        _ => FileSystemEntryType.Unknown
    };

    private static ExtImageInfoDto[] MapExtImageInfo(Twain32.ExtImageInfo? info)
    {
        if (info is null || info.Count == 0)
        {
            return Array.Empty<ExtImageInfoDto>();
        }

        var result = new List<ExtImageInfoDto>(info.Count);
        for (var index = 0; index < info.Count; index++)
        {
            var item = info[index];
            if (item is null)
            {
                continue;
            }

            string? value = null;
            if (item.IsSuccess)
            {
                value = item.Value switch
                {
                    null => null,
                    byte[] bytes => Convert.ToBase64String(bytes),
                    _ => Convert.ToString(item.Value, System.Globalization.CultureInfo.InvariantCulture)
                };
            }

            result.Add(new ExtImageInfoDto { InfoId = (int)item.InfoId, Value = value });
        }

        return result.ToArray();
    }

    private static ImageInfoDto MapImageInfo(Twain32.ImageInfo info) => new ImageInfoDto
    {
        Width = info.ImageWidth,
        Length = info.ImageLength,
        ImageWidth = info.ImageWidth,
        ImageLength = info.ImageLength,
        BitsPerPixel = info.BitsPerPixel,
        SamplesPerPixel = info.BitsPerSample?.Length ?? 0,
        Compression = (int)info.Compression,
        PixelType = (int)info.PixelType,
        PlanarChunky = info.Planar ? 1 : 0,
        XResolution = info.XResolution,
        YResolution = info.YResolution
    };
}
