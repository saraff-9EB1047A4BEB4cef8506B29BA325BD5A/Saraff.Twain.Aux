using System;
using System.Threading;
using Saraff.Twain.Aux.Contracts;

namespace Saraff.Twain.Aux.Client;

/// <summary>
/// Blocking compatibility facade. Prefer the async <see cref="TwainAuxClient"/> API.
/// </summary>
[Obsolete("Use the async TwainAuxClient API instead.")]
public sealed class TwainAuxClientSync
{
    private readonly TwainAuxClient _client;

    internal TwainAuxClientSync(TwainAuxClient client)
    {
        this._client = client;
    }

    public HostInfo Info => this._client.Info;

    public TransferResult? LastTransfer => this._client.LastTransfer;

    public event EventHandler<XferDoneEventArgs>? XferDone
    {
        add => this._client.XferDone += value;
        remove => this._client.XferDone -= value;
    }

    public event EventHandler<EndXferEventArgs>? EndXfer
    {
        add => this._client.EndXfer += value;
        remove => this._client.EndXfer -= value;
    }

    public event EventHandler<AcquireCompletedDto>? AcquireCompleted
    {
        add => this._client.AcquireCompleted += value;
        remove => this._client.AcquireCompleted -= value;
    }

    public event EventHandler<AcquireErrorDto>? AcquireError
    {
        add => this._client.AcquireError += value;
        remove => this._client.AcquireError -= value;
    }

    public event EventHandler<TransferResult>? TransferCompleted
    {
        add => this._client.TransferCompleted += value;
        remove => this._client.TransferCompleted -= value;
    }

    public void OpenDsm()
        => this._client.OpenDsmAsync(CancellationToken.None).GetAwaiter().GetResult();

    public void CloseDsm()
        => this._client.CloseDsmAsync(CancellationToken.None).GetAwaiter().GetResult();

    public SourceInfo[] GetSources()
        => this._client.GetSourcesAsync(CancellationToken.None).GetAwaiter().GetResult();

    public bool OpenDataSource()
        => this._client.OpenDataSourceAsync(CancellationToken.None).GetAwaiter().GetResult();

    public bool CloseDataSource()
        => this._client.CloseDataSourceAsync(CancellationToken.None).GetAwaiter().GetResult();

    public void Acquire(AcquireRequest request)
        => this._client.AcquireAsync(request, CancellationToken.None).GetAwaiter().GetResult();

    public void CancelAcquire()
        => this._client.CancelAcquireAsync(CancellationToken.None).GetAwaiter().GetResult();

    public HostState GetState()
        => this._client.GetStateAsync(CancellationToken.None).GetAwaiter().GetResult();

    public bool IsFileSystemSupported()
        => this._client.IsFileSystemSupportedAsync(CancellationToken.None).GetAwaiter().GetResult();

    public string ChangeFileSystemDirectory(string path)
        => this._client.ChangeFileSystemDirectoryAsync(path, CancellationToken.None).GetAwaiter().GetResult();

    public FileSystemEntryDto? GetFileSystemInfo(string? path = null)
        => this._client.GetFileSystemInfoAsync(path, CancellationToken.None).GetAwaiter().GetResult();

    public FileSystemEntryDto? GetFirstFile()
        => this._client.GetFirstFileAsync(CancellationToken.None).GetAwaiter().GetResult();

    public FileSystemEntryDto? GetNextFile()
        => this._client.GetNextFileAsync(CancellationToken.None).GetAwaiter().GetResult();

    public void CloseFileSystemContext()
        => this._client.CloseFileSystemContextAsync(CancellationToken.None).GetAwaiter().GetResult();

    public FileSystemEntryDto[] GetFileSystemEntries()
        => this._client.GetFileSystemEntriesAsync(CancellationToken.None).GetAwaiter().GetResult();

    public FileSystemEntryDto[] GetFileSystemCameras()
        => this._client.GetFileSystemCamerasAsync(CancellationToken.None).GetAwaiter().GetResult();

    public void Shutdown()
        => this._client.ShutdownAsync(CancellationToken.None).GetAwaiter().GetResult();
}
