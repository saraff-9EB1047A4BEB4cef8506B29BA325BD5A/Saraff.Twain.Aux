using System;
using System.Threading;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Rpc;
using Saraff.Twain.Aux.Threading;
using Saraff.Twain.Aux.Transport;

namespace Saraff.Twain.Aux.Host;

public static class AuxHostEndpoint
{
    public static async Task RunAsync(
        IAuxTransport transport,
        Func<ITwainClientCallbacks, ITwainEngine> engineFactory,
        StaDispatcher dispatcher,
        HostOptions options,
        CancellationToken cancellationToken = default)
    {
        if (transport is null)
        {
            throw new ArgumentNullException(nameof(transport));
        }

        if (engineFactory is null)
        {
            throw new ArgumentNullException(nameof(engineFactory));
        }

        dispatcher.Start();

        await using var connection = RpcConnection.Create(transport);
        var callbacks = new JsonRpcClientCallbacks(connection.Rpc);
        var engine = engineFactory(callbacks);
        var target = new TwainHostTarget(engine, dispatcher, options);

        connection.AddLocalTarget(target);
        await connection.StartAsync().ConfigureAwait(false);

        var stop = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using (cancellationToken.Register(() => stop.TrySetResult(true)))
        {
            await Task.WhenAny(connection.Completion, stop.Task).ConfigureAwait(false);
        }
    }
}
