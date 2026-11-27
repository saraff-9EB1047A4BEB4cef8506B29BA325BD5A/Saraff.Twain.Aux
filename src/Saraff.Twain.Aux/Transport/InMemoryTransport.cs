using System;
using System.IO;
using System.IO.Pipelines;
using System.Threading;
using System.Threading.Tasks;

namespace Saraff.Twain.Aux.Transport;

public sealed class InMemoryTransport : IAuxTransport
{
    private readonly TaskCompletionSource<int> _exit =
        new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Stream _input;
    private readonly Stream _output;

    private InMemoryTransport(Stream input, Stream output)
    {
        this._input = input;
        this._output = output;
    }

    public Stream Input => this._input;

    public Stream Output => this._output;

    public static (InMemoryTransport Client, InMemoryTransport Server) CreatePair()
    {
        var clientToServer = new Pipe(new PipeOptions(useSynchronizationContext: false));
        var serverToClient = new Pipe(new PipeOptions(useSynchronizationContext: false));

        var client = new InMemoryTransport(
            serverToClient.Reader.AsStream(),
            clientToServer.Writer.AsStream());
        var server = new InMemoryTransport(
            clientToServer.Reader.AsStream(),
            serverToClient.Writer.AsStream());

        return (client, server);
    }

    public Task<int> WaitForExitAsync(CancellationToken cancellationToken)
    {
        using (cancellationToken.Register(() => this._exit.TrySetCanceled(cancellationToken)))
        {
            return this._exit.Task;
        }
    }

    public void Kill()
    {
        this._exit.TrySetResult(0);
    }

    public async ValueTask DisposeAsync()
    {
        this._exit.TrySetResult(0);

        try
        {
            this._input.Dispose();
        }
        catch
        {
        }

        try
        {
            this._output.Dispose();
        }
        catch
        {
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }
}
