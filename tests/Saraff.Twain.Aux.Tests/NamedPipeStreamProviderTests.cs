using System;
using System.IO;
using System.IO.Pipes;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Transfers;
using Xunit;

namespace Saraff.Twain.Aux.Tests;

public sealed class NamedPipeStreamProviderTests
{
    [Fact]
    public async Task ConnectsToClientPipeAndWritesBytes()
    {
        var pipeName = "saraff-twain-aux-test-" + Guid.NewGuid().ToString("N");
        var session = new TransferSession
        {
            PendingSink = new NativeSinkDto { PipeName = pipeName, TimeoutMs = 5000 }
        };
        var provider = new NamedPipeStreamProvider(session);

        using var server = new NamedPipeServerStream(
            pipeName,
            PipeDirection.In,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous);
        var readTask = Task.Run(async () =>
        {
            await server.WaitForConnectionAsync();
            var buffer = new byte[4];
            var offset = 0;
            while (offset < buffer.Length)
            {
                var read = await server.ReadAsync(buffer, offset, buffer.Length - offset);
                if (read == 0)
                {
                    break;
                }

                offset += read;
            }

            return buffer;
        });

        using (var stream = provider.GetStream())
        {
            stream.Write(new byte[] { 1, 2, 3, 4 }, 0, 4);
        }

        var data = await readTask;
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, data);
        Assert.True(session.LastTransferUsedPipe);
    }

    [Fact]
    public void FallsBackToMemoryWhenNoSinkIsConfigured()
    {
        var session = new TransferSession();
        var provider = new NamedPipeStreamProvider(session);

        using (var stream = provider.GetStream())
        {
            stream.Write(new byte[] { 9, 8, 7 }, 0, 3);
        }

        session.Complete();

        Assert.False(session.LastTransferUsedPipe);
        Assert.Equal(new byte[] { 9, 8, 7 }, session.LastNativeBytes);
    }
}
