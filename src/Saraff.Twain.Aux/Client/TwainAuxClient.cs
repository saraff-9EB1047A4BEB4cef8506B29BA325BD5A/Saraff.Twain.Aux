using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Composition;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Transport;

namespace Saraff.Twain.Aux.Client;

public enum HostLaunchMode
{
    Auto,
    CurrentUser,
    InteractiveUser
}

public sealed class TwainAuxClientOptions
{
    public string? HostPath { get; set; }

    public string HostExecutableName { get; set; } = "Saraff.Twain.Aux.Sample.Host.exe";

    public string? WorkingDirectory { get; set; }

    public string? Arguments { get; set; }

    public string ProtocolVersion { get; set; } = AuxProtocol.Version;

    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(10);

    public Func<IAuxTransport>? TransportFactory { get; set; }

    public Action<Saraff.IoC.ServiceContainer>? ConfigureServices { get; set; }

    public NativeImageFormat NativeFormat { get; set; } = NativeImageFormat.Bmp;

    public long MaxNativeImageBytes { get; set; } = 512L * 1024 * 1024;

    public long MaxMemoryImageBytes { get; set; } = 256L * 1024 * 1024;

    public int PipeConnectTimeoutMs { get; set; } = 30000;

    public string? TransferDirectory { get; set; }

    public bool DeleteTransferredFiles { get; set; } = true;

    public HostLaunchMode LaunchMode { get; set; } = HostLaunchMode.Auto;

    public bool FallbackToCurrentUser { get; set; }
}

public sealed class TwainAuxClient : IAsyncDisposable
{
    private readonly Saraff.IoC.ServiceContainer _container;
    private readonly TwainAuxClientSession _session;
    private int _disposed;

    internal TwainAuxClient(Saraff.IoC.ServiceContainer container, TwainAuxClientSession session)
    {
        this._container = container;
        this._session = session;
    }

    public ITwainHost Host => this._session.Host;

    public ITwainFileSystemHost FileSystemHost => this._session.FileSystemHost;

    public TwainClientCallbacks Callbacks => this._session.Callbacks;

    public HostInfo Info => this._session.Info;

    public TransferResult? LastTransfer => this._session.Coordinator.LastTransfer;

#pragma warning disable CS0618
    public TwainAuxClientSync Sync => new TwainAuxClientSync(this);
#pragma warning restore CS0618

    public event EventHandler<TransferResult>? TransferCompleted
    {
        add => this._session.Coordinator.TransferCompleted += value;
        remove => this._session.Coordinator.TransferCompleted -= value;
    }

    public Saraff.IoC.ServiceContainer Services => this._container;

    public event EventHandler<XferDoneEventArgs>? XferDone
    {
        add => this._session.Callbacks.XferDone += value;
        remove => this._session.Callbacks.XferDone -= value;
    }

    public event EventHandler<EndXferEventArgs>? EndXfer
    {
        add => this._session.Callbacks.EndXfer += value;
        remove => this._session.Callbacks.EndXfer -= value;
    }

    public event EventHandler<SetupMemXferEventArgs>? SetupMemXfer
    {
        add => this._session.Callbacks.SetupMemXfer += value;
        remove => this._session.Callbacks.SetupMemXfer -= value;
    }

    public event EventHandler<MemXferEventArgs>? MemXfer
    {
        add => this._session.Callbacks.MemXfer += value;
        remove => this._session.Callbacks.MemXfer -= value;
    }

    public event EventHandler<MemTiffCompletedDto>? MemTiffCompleted
    {
        add => this._session.Callbacks.MemTiffCompleted += value;
        remove => this._session.Callbacks.MemTiffCompleted -= value;
    }

    public event EventHandler<SetupFileXferEventArgs>? SetupFileXfer
    {
        add => this._session.Callbacks.SetupFileXfer += value;
        remove => this._session.Callbacks.SetupFileXfer -= value;
    }

    public event EventHandler<FileXferEventArgs>? FileXfer
    {
        add => this._session.Callbacks.FileXfer += value;
        remove => this._session.Callbacks.FileXfer -= value;
    }

    public event EventHandler<AcquireCompletedDto>? AcquireCompleted
    {
        add => this._session.Callbacks.AcquireCompleted += value;
        remove => this._session.Callbacks.AcquireCompleted -= value;
    }

    public event EventHandler<AcquireErrorDto>? AcquireError
    {
        add => this._session.Callbacks.AcquireError += value;
        remove => this._session.Callbacks.AcquireError -= value;
    }

    public event EventHandler<DeviceEventDto>? DeviceEvent
    {
        add => this._session.Callbacks.DeviceEvent += value;
        remove => this._session.Callbacks.DeviceEvent -= value;
    }

    public static async Task<TwainAuxClient> ConnectAsync(
        TwainAuxClientOptions options,
        CancellationToken cancellationToken = default)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        IAuxTransport transport;
        if (options.TransportFactory is not null)
        {
            transport = options.TransportFactory();
        }
        else
        {
            if (string.IsNullOrWhiteSpace(options.HostPath))
            {
                throw new ArgumentException("HostPath is required when TransportFactory is not set.", nameof(options));
            }

            var hostPath = ResolveHostPath(options);
            var interactive = options.LaunchMode == HostLaunchMode.InteractiveUser ||
                              (options.LaunchMode == HostLaunchMode.Auto && !IsInteractiveSession());
            if (interactive)
            {
                try
                {
                    transport = ImpersonatedProcessTransport.Start(hostPath, options.WorkingDirectory, options.Arguments);
                }
                catch when (options.FallbackToCurrentUser)
                {
                    transport = ProcessTransport.Start(hostPath, options.WorkingDirectory, options.Arguments);
                }
            }
            else
            {
                transport = ProcessTransport.Start(hostPath, options.WorkingDirectory, options.Arguments);
            }
        }

        var container = new Saraff.IoC.ServiceContainer();
        container.RegisterInstance<TwainAuxClientOptions>(options);
        container.RegisterInstance<IAuxTransport>(transport);
        container.Register<TwainAuxClientSession>(
            _ => new TwainAuxClientSession(transport, options),
            Saraff.IoC.ServiceLifetime.Singleton,
            null);

        options.ConfigureServices?.Invoke(container);

        var session = container.Resolve<TwainAuxClientSession>();
        try
        {
            await session.InitializeAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await session.DisposeAsync().ConfigureAwait(false);
            await container.DisposeContainerAsync().ConfigureAwait(false);
            throw;
        }

        return new TwainAuxClient(container, session);
    }

    private static bool IsInteractiveSession()
    {
        try
        {
            return Environment.UserInteractive && Process.GetCurrentProcess().SessionId != 0;
        }
        catch
        {
            return false;
        }
    }

    private static string ResolveHostPath(TwainAuxClientOptions options)
    {
        var path = options.HostPath!;
        if (!Directory.Exists(path))
        {
            return path;
        }

        var preferred = Environment.Is64BitProcess ? "x64" : "x86";
        var fallback = preferred == "x64" ? "x86" : "x64";
        foreach (var architecture in new[] { preferred, fallback })
        {
            var candidate = Path.Combine(path, architecture, options.HostExecutableName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException(
            "Host executable not found under the architecture directories: " + path, options.HostExecutableName);
    }

    public Task OpenDsmAsync(CancellationToken cancellationToken = default)
        => this.Host.OpenDsmAsync(EmptyRequest.Instance, cancellationToken);

    public Task CloseDsmAsync(CancellationToken cancellationToken = default)
        => this.Host.CloseDsmAsync(EmptyRequest.Instance, cancellationToken);

    public Task<SourceInfo[]> GetSourcesAsync(CancellationToken cancellationToken = default)
        => this.Host.GetSourcesAsync(EmptyRequest.Instance, cancellationToken);

    public Task<bool> OpenDataSourceAsync(CancellationToken cancellationToken = default)
        => this.Host.OpenDataSourceAsync(EmptyRequest.Instance, cancellationToken);

    public Task<bool> CloseDataSourceAsync(CancellationToken cancellationToken = default)
        => this.Host.CloseDataSourceAsync(EmptyRequest.Instance, cancellationToken);

    public Task AcquireAsync(AcquireRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (request.Mode == TransferMode.MemoryTiff && (this.Info.Features & AuxFeatures.MemoryTiff) == 0)
        {
            throw new NotSupportedException("The host does not support TransferMode.MemoryTiff.");
        }

        if (request.Mode == TransferMode.MemoryMultipageTiff &&
            (this.Info.Features & AuxFeatures.MemoryMultipageTiff) == 0)
        {
            throw new NotSupportedException("The host does not support TransferMode.MemoryMultipageTiff.");
        }

        ValidateTiffCompression(request);

        this._session.Coordinator.BeginAcquire(request);
        return this.Host.AcquireAsync(request, cancellationToken);
    }

    private void ValidateTiffCompression(AcquireRequest request)
    {
        if (request.Mode != TransferMode.MemoryTiff && request.Mode != TransferMode.MemoryMultipageTiff)
        {
            return;
        }

        var requested = request.Transfer?.TiffCompression;
        if (string.IsNullOrWhiteSpace(requested))
        {
            return;
        }

        var found = this.Info.TiffCompressions.Any(info =>
            string.Equals(info.Name, requested, StringComparison.OrdinalIgnoreCase) ||
            int.TryParse(requested, out var id) && info.Id == id);
        if (!found)
        {
            throw new NotSupportedException(
                "TIFF compression is not supported by the host: " + requested + ". Supported: " +
                string.Join(", ", this.Info.TiffCompressions.Select(info => info.Name)) + ".");
        }
    }

    public Task CancelAcquireAsync(CancellationToken cancellationToken = default)
        => this.Host.CancelAcquireAsync(EmptyRequest.Instance, cancellationToken);

    public Task<HostState> GetStateAsync(CancellationToken cancellationToken = default)
        => this.Host.GetStateAsync(EmptyRequest.Instance, cancellationToken);

    public Task<bool> IsFileSystemSupportedAsync(CancellationToken cancellationToken = default)
    {
        this.EnsureFileSystemFeature();
        return this.FileSystemHost.IsFileSystemSupportedAsync(EmptyRequest.Instance, cancellationToken);
    }

    public Task<string> ChangeFileSystemDirectoryAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        this.EnsureFileSystemFeature();
        if (path is null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        return this.FileSystemHost.ChangeFileSystemDirectoryAsync(
            new ChangeFileSystemDirectoryRequest { Path = path },
            cancellationToken);
    }

    public Task<FileSystemEntryDto?> GetFileSystemInfoAsync(
        string? path = null,
        CancellationToken cancellationToken = default)
    {
        this.EnsureFileSystemFeature();
        return this.FileSystemHost.GetFileSystemInfoAsync(
            new GetFileSystemInfoRequest { Path = path },
            cancellationToken);
    }

    public Task<FileSystemEntryDto?> GetFirstFileAsync(CancellationToken cancellationToken = default)
    {
        this.EnsureFileSystemFeature();
        return this.FileSystemHost.GetFirstFileAsync(EmptyRequest.Instance, cancellationToken);
    }

    public Task<FileSystemEntryDto?> GetNextFileAsync(CancellationToken cancellationToken = default)
    {
        this.EnsureFileSystemFeature();
        return this.FileSystemHost.GetNextFileAsync(EmptyRequest.Instance, cancellationToken);
    }

    public Task CloseFileSystemContextAsync(CancellationToken cancellationToken = default)
    {
        this.EnsureFileSystemFeature();
        return this.FileSystemHost.CloseFileSystemContextAsync(EmptyRequest.Instance, cancellationToken);
    }

    public Task<FileSystemEntryDto[]> GetFileSystemEntriesAsync(CancellationToken cancellationToken = default)
    {
        this.EnsureFileSystemFeature();
        return this.FileSystemHost.GetFileSystemEntriesAsync(EmptyRequest.Instance, cancellationToken);
    }

    public Task<FileSystemEntryDto[]> GetFileSystemCamerasAsync(CancellationToken cancellationToken = default)
    {
        this.EnsureFileSystemFeature();
        return this.FileSystemHost.GetFileSystemCamerasAsync(EmptyRequest.Instance, cancellationToken);
    }

    private void EnsureFileSystemFeature()
    {
        if ((this.Info.Features & AuxFeatures.FileSystem) == 0)
        {
            throw new NotSupportedException("The host does not support the TWAIN file system.");
        }
    }

    public Task ShutdownAsync(CancellationToken cancellationToken = default)
        => this.Host.ShutdownAsync(EmptyRequest.Instance, cancellationToken);

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref this._disposed, 1) != 0)
        {
            return;
        }

        await this._session.DisposeAsync().ConfigureAwait(false);
        await this._container.DisposeContainerAsync().ConfigureAwait(false);
    }
}
