using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Transport;
using StreamJsonRpc;

namespace Saraff.Twain.Aux.Rpc;

public sealed class RpcConnection : IAsyncDisposable
{
    private readonly IAuxTransport _transport;
    private readonly LengthHeaderMessageHandler _handler;
    private readonly SystemTextJsonFormatter _formatter;
    private readonly JsonRpc _rpc;
    private int _started;

    private RpcConnection(IAuxTransport transport)
    {
        this._transport = transport;
        this._formatter = new SystemTextJsonFormatter
        {
            JsonSerializerOptions = JsonDefaults.Options
        };

        this._handler = new LengthHeaderMessageHandler(transport.Output, transport.Input, this._formatter);
        this._rpc = new JsonRpc(this._handler)
        {
            SynchronizationContext = null
        };
    }

    public JsonRpc Rpc => this._rpc;

    public Task Completion => this._rpc.Completion;

    public static RpcConnection Create(IAuxTransport transport, params object[] localTargets)
    {
        var connection = new RpcConnection(transport);
        foreach (var target in localTargets)
        {
            connection.AddLocalTarget(target);
        }

        return connection;
    }

    public void AddLocalTarget(object target)
    {
        if (target is null)
        {
            throw new ArgumentNullException(nameof(target));
        }

        if (Volatile.Read(ref this._started) != 0)
        {
            throw new InvalidOperationException("Local RPC targets must be registered before the connection is started.");
        }

        this._rpc.AddLocalRpcTarget(target);
    }

    public Task StartAsync()
    {
        if (Interlocked.Exchange(ref this._started, 1) == 0)
        {
            this._rpc.StartListening();
        }

        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            this._rpc.Dispose();
        }
        catch
        {
        }

        await this._transport.DisposeAsync().ConfigureAwait(false);
    }
}
