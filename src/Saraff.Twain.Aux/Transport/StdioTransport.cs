using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Saraff.Twain.Aux.Transport;

public sealed class StdioTransport : IAuxTransport
{
    private readonly TaskCompletionSource<int> _exit =
        new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _disposed;

    private StdioTransport(Stream input, Stream output)
    {
        this.Input = input;
        this.Output = output;
    }

    public Stream Input { get; }

    public Stream Output { get; }

    public static StdioTransport Create()
    {
        var input = Console.OpenStandardInput();
        var output = Console.OpenStandardOutput();

        // Protect the protocol stream: user code in the host must use stderr, never stdout.
        Console.SetIn(TextReader.Null);
        Console.SetOut(Console.Error);

        return new StdioTransport(input, output);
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

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref this._disposed, 1) == 0)
        {
            this._exit.TrySetResult(0);
        }

        return default;
    }
}
