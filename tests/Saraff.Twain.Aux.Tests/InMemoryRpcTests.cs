using System;
using System.Threading;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Client;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Host;
using Saraff.Twain.Aux.Rpc;
using Saraff.Twain.Aux.Threading;
using Saraff.Twain.Aux.Transport;
using Xunit;

namespace Saraff.Twain.Aux.Tests;

public sealed class InMemoryRpcTests
{
    [Fact]
    public async Task HandshakeAndBasicCallsRunOnStaThread()
    {
        var pair = InMemoryTransport.CreatePair();
        var dispatcher = new StaDispatcher();
        dispatcher.Start();

        FakeTwainEngine? engine = null;
        var hostTask = AuxHostEndpoint.RunAsync(
            pair.Server,
            callbacks => engine = new FakeTwainEngine(callbacks, dispatcher),
            dispatcher,
            new HostOptions(),
            CancellationToken.None);

        var client = await TwainAuxClient.ConnectAsync(new TwainAuxClientOptions
        {
            TransportFactory = () => pair.Client,
            ConnectTimeout = TimeSpan.FromSeconds(10)
        });

        try
        {
            Assert.Equal(AuxProtocol.Version, client.Info.ProtocolVersion);
            Assert.Equal("1.0.34", client.Info.TwainPackageVersion);
            Assert.True((client.Info.Features & AuxFeatures.NativeTransfer) != 0);

            await client.OpenDsmAsync();
            var sources = await client.GetSourcesAsync();
            Assert.Equal(2, sources.Length);
            Assert.Equal("Fake Scanner 1", sources[0].ProductName);

            Assert.True(await client.OpenDataSourceAsync());
            var state = await client.GetStateAsync();
            Assert.True(state.IsDsmOpen);
            Assert.True(state.IsSourceOpen);

            await client.AcquireAsync(new AcquireRequest { Mode = TransferMode.Memory });
            Assert.Equal(1, engine!.AcquireCount);
            Assert.True(engine.AllCallsWereOnDispatcherThread);
        }
        finally
        {
            await client.DisposeAsync();
        }

        await WaitForHostAsync(hostTask);
        await dispatcher.DisposeAsync();
    }

    [Fact]
    public async Task ProtocolMismatchIsRejected()
    {
        var pair = InMemoryTransport.CreatePair();
        var dispatcher = new StaDispatcher();
        dispatcher.Start();

        var hostTask = AuxHostEndpoint.RunAsync(
            pair.Server,
            callbacks => new FakeTwainEngine(callbacks, dispatcher),
            dispatcher,
            new HostOptions(),
            CancellationToken.None);

        var exception = await Assert.ThrowsAsync<TwainRemoteException>(() => TwainAuxClient.ConnectAsync(new TwainAuxClientOptions
        {
            TransportFactory = () => pair.Client,
            ProtocolVersion = "3.0",
            ConnectTimeout = TimeSpan.FromSeconds(10)
        }));

        Assert.Contains("Protocol mismatch", exception.Message, StringComparison.OrdinalIgnoreCase);

        await WaitForHostAsync(hostTask);
        await dispatcher.DisposeAsync();
    }

    [Fact]
    public async Task UnsupportedTiffCompressionIsRejectedBeforeAcquire()
    {
        var pair = InMemoryTransport.CreatePair();
        var dispatcher = new StaDispatcher();
        dispatcher.Start();

        var hostTask = AuxHostEndpoint.RunAsync(
            pair.Server,
            callbacks => new FakeTwainEngine(callbacks, dispatcher),
            dispatcher,
            new HostOptions(),
            CancellationToken.None);

        var client = await TwainAuxClient.ConnectAsync(new TwainAuxClientOptions
        {
            TransportFactory = () => pair.Client,
            ConnectTimeout = TimeSpan.FromSeconds(10)
        });

        try
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => client.AcquireAsync(new AcquireRequest
            {
                Mode = TransferMode.MemoryTiff,
                Transfer = new TransferOptions { TiffCompression = "JPEG" }
            }));
        }
        finally
        {
            await client.DisposeAsync();
        }

        await WaitForHostAsync(hostTask);
        await dispatcher.DisposeAsync();
    }

    private static async Task WaitForHostAsync(Task hostTask)
    {
        var completed = await Task.WhenAny(hostTask, Task.Delay(TimeSpan.FromSeconds(10)));
        Assert.Same(hostTask, completed);
        await hostTask;
    }
}
