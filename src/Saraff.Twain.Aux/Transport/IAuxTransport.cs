using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Saraff.Twain.Aux.Transport;

public interface IAuxTransport : IAsyncDisposable
{
    Stream Input { get; }

    Stream Output { get; }

    Task<int> WaitForExitAsync(CancellationToken cancellationToken);

    void Kill();
}
