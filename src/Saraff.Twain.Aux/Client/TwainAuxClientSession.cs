using System;
using System.Threading;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Rpc;
using Saraff.Twain.Aux.Transport;

namespace Saraff.Twain.Aux.Client;

public sealed class TwainAuxClientSession : IAsyncDisposable
{
    private readonly IAuxTransport _transport;
    private readonly TwainAuxClientOptions _options;
    private RpcConnection? _connection;
    private TwainClientCallbacks? _callbacks;
    private JsonRpcHostProxy? _host;
    private AutomaticTransferCoordinator? _coordinator;
    private bool _ownsTransferDirectory;
    private int _disposed;

    internal TwainAuxClientSession(IAuxTransport transport, TwainAuxClientOptions options)
    {
        this._transport = transport;
        this._options = options;
    }

    public ITwainHost Host => this._host ?? throw new InvalidOperationException("The client session is not initialized.");

    public ITwainFileSystemHost FileSystemHost =>
        this._host ?? throw new InvalidOperationException("The client session is not initialized.");

    public TwainClientCallbacks Callbacks => this._callbacks ?? throw new InvalidOperationException("The client session is not initialized.");

    public HostInfo Info { get; private set; } = new HostInfo();

    public string TransferDirectory { get; private set; } = string.Empty;

    internal AutomaticTransferCoordinator Coordinator
        => this._coordinator ?? throw new InvalidOperationException("The client session is not initialized.");

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        this._callbacks = new TwainClientCallbacks();
        this._connection = RpcConnection.Create(this._transport, this._callbacks);
        await this._connection.StartAsync().ConfigureAwait(false);
        this._host = new JsonRpcHostProxy(this._connection.Rpc);

        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            timeout.CancelAfter(this._options.ConnectTimeout);
            this.Info = await this._host.HelloAsync(
                new HelloRequest
                {
                    ProtocolVersion = this._options.ProtocolVersion,
                    ClientVersion = typeof(TwainAuxClient).Assembly.GetName().Version?.ToString(),
                    ClientUserSid = GetCurrentUserSid(),
                    TransferDirectory = this._options.TransferDirectory
                },
                timeout.Token).ConfigureAwait(false);
        }

        this._ownsTransferDirectory = string.IsNullOrWhiteSpace(this._options.TransferDirectory);
        this.TransferDirectory = TransferDirectoryFactory.Create(this._options.TransferDirectory, this.Info.UserSid);
        this._coordinator = new AutomaticTransferCoordinator(this._options, this._host, this.TransferDirectory, this.Info.UserSid, GetCurrentUserSid());
        this._callbacks.Coordinator = this._coordinator;
    }

    private static string? GetCurrentUserSid()
    {
        try
        {
            return System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value;
        }
        catch
        {
            return null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref this._disposed, 1) != 0)
        {
            return;
        }

        if (this._host is not null)
        {
            try
            {
                using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2)))
                {
                    await this._host.ShutdownAsync(EmptyRequest.Instance, timeout.Token).ConfigureAwait(false);
                }
            }
            catch
            {
            }
        }

        if (this._coordinator is not null)
        {
            await this._coordinator.DisposeAsync().ConfigureAwait(false);
        }

        if (this._connection is not null)
        {
            await this._connection.DisposeAsync().ConfigureAwait(false);
        }
        else
        {
            await this._transport.DisposeAsync().ConfigureAwait(false);
        }

        if (this._ownsTransferDirectory && !string.IsNullOrWhiteSpace(this.TransferDirectory))
        {
            try
            {
                System.IO.Directory.Delete(this.TransferDirectory, recursive: true);
            }
            catch
            {
            }
        }
    }
}
