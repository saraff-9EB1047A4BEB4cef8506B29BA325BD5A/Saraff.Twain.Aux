using System;
using System.Threading;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Threading;

namespace Saraff.Twain.Aux.Host;

internal sealed class TwainHostTarget : ITwainHost, ITwainFileSystemHost
{
    private readonly ITwainEngine _engine;
    private readonly StaDispatcher _dispatcher;
    private readonly HostOptions _options;

    public TwainHostTarget(ITwainEngine engine, StaDispatcher dispatcher, HostOptions options)
    {
        this._engine = engine;
        this._dispatcher = dispatcher;
        this._options = options;
    }

    private ITwainFileSystemEngine FileSystemEngine =>
        this._engine as ITwainFileSystemEngine ??
        throw new NotSupportedException("The TWAIN engine does not support the file system.");

    public Task<HostInfo> HelloAsync(HelloRequest request, CancellationToken cancellationToken)
    {
        if (!Version.TryParse(request.ProtocolVersion, out var version) || version.Major != AuxProtocol.Major)
        {
            throw new InvalidOperationException(
                "Protocol mismatch: client '" + request.ProtocolVersion + "', host '" + AuxProtocol.Version + "'.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(this._engine.GetHostInfo);
    }

    public Task OpenDsmAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(this._engine.OpenDsm);
    }

    public Task CloseDsmAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(this._engine.CloseDsm);
    }

    public Task<SourceInfo[]> GetSourcesAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(this._engine.GetSources);
    }

    public Task<int> GetDefaultSourceAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(this._engine.GetDefaultSource);
    }

    public Task SetDefaultSourceAsync(SetSourceRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this._engine.SetDefaultSource(request.Index));
    }

    public Task<bool> SelectSourceAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(this._engine.SelectSource);
    }

    public Task<bool> OpenDataSourceAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(this._engine.OpenDataSource);
    }

    public Task<bool> CloseDataSourceAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(this._engine.CloseDataSource);
    }

    public Task<CapabilityValue> GetCapabilityAsync(CapabilityRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this._engine.GetCapability(request));
    }

    public Task SetCapabilityAsync(SetCapabilityRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this._engine.SetCapability(request));
    }

    public Task ResetCapabilityAsync(CapabilityRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this._engine.ResetCapability(request.Name));
    }

    public Task ResetAllCapabilitiesAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(this._engine.ResetAllCapabilities);
    }

    public Task<int> IsCapabilitySupportedAsync(CapabilityRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this._engine.IsCapabilitySupported(request.Name));
    }

    public Task AcquireAsync(AcquireRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this._engine.Acquire(request));
    }

    public Task CancelAcquireAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(this._engine.CancelAcquire);
    }

    public Task<ImageInfoDto> GetImageInfoAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(this._engine.GetImageInfo);
    }

    public Task<ExtImageInfoDto[]> GetExtImageInfoAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(this._engine.GetExtImageInfo);
    }

    public Task<string> GetSourceProductNameAsync(SourceIndexRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this._engine.GetSourceProductName(request.Index));
    }

    public Task<SourceIdentityDto> GetSourceIdentityAsync(SourceIndexRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this._engine.GetSourceIdentity(request.Index));
    }

    public Task<bool> GetIsSourceTwain2CompatibleAsync(SourceIndexRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this._engine.GetIsSourceTwain2Compatible(request.Index));
    }

    public Task<byte[]> GetImageBytesAsync(ImageIndexRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this._engine.GetImageBytes(request.Index));
    }

    public Task<FileInfoDto> GetImageFileAsync(ImageIndexRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this._engine.GetImageFile(request.Index));
    }

    public Task<ColorPaletteDto> GetPaletteAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(this._engine.GetPalette);
    }

    public Task<ColorPaletteDto> GetDefaultPaletteAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(this._engine.GetDefaultPalette);
    }

    public Task SetPaletteAsync(SetPaletteRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this._engine.SetPalette(request.Palette));
    }

    public Task ResetPaletteAsync(SetPaletteRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this._engine.ResetPalette(request.Palette));
    }

    public Task<HostState> GetStateAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(this._engine.GetState);
    }

    public Task<bool> IsFileSystemSupportedAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this.FileSystemEngine.IsFileSystemSupported());
    }

    public Task<string> ChangeFileSystemDirectoryAsync(
        ChangeFileSystemDirectoryRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this.FileSystemEngine.ChangeFileSystemDirectory(request.Path));
    }

    public Task<FileSystemEntryDto?> GetFileSystemInfoAsync(
        GetFileSystemInfoRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this.FileSystemEngine.GetFileSystemInfo(request.Path));
    }

    public Task<FileSystemEntryDto?> GetFirstFileAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this.FileSystemEngine.GetFirstFile());
    }

    public Task<FileSystemEntryDto?> GetNextFileAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this.FileSystemEngine.GetNextFile());
    }

    public Task CloseFileSystemContextAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this.FileSystemEngine.CloseFileSystemContext());
    }

    public Task<FileSystemEntryDto[]> GetFileSystemEntriesAsync(
        EmptyRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this.FileSystemEngine.GetFileSystemEntries());
    }

    public Task<FileSystemEntryDto[]> GetFileSystemCamerasAsync(
        EmptyRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._dispatcher.InvokeAsync(() => this.FileSystemEngine.GetFileSystemCameras());
    }

    public Task ShutdownAsync(EmptyRequest request, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
