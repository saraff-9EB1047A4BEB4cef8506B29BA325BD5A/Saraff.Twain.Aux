using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Client;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Host;
using Saraff.Twain.Aux.Threading;
using Saraff.Twain.Aux.Transfers;
using Saraff.Twain.Aux.Transport;
using Xunit;

namespace Saraff.Twain.Aux.Tests;

internal sealed class MemoryTiffFakeTwainEngine : FakeTwainEngine
{
    public MemoryTiffFakeTwainEngine(ITwainClientCallbacks callbacks, StaDispatcher dispatcher)
        : base(callbacks, dispatcher)
    {
    }

    public override void Acquire(AcquireRequest request)
    {
        this.CheckThread();
        var info = new ImageInfoDto
        {
            ImageWidth = 2,
            ImageLength = 2,
            BitsPerPixel = 24,
            SamplesPerPixel = 3,
            Compression = 0,
            PlanarChunky = 0
        };

        var setup = this._callbacks.OnSetupMemXferAsync(new SetupMemXferDto
        {
            ImageIndex = 0,
            ImageInfo = info,
            BufferSize = 8
        }).GetAwaiter().GetResult();

        if (setup.Cancel || setup.NativeSink is null)
        {
            this._callbacks.OnAcquireErrorAsync(new AcquireErrorDto
            {
                Error = new TwainErrorDto { Type = "MemoryTiff", Message = "No TIFF sink." }
            }).GetAwaiter().GetResult();
            return;
        }

        var accumulator = new MemoryTiffAccumulator(info, null, 1024);
        accumulator.Add(new MemChunkDto
        {
            ChunkIndex = 0,
            Columns = 2,
            Rows = 1,
            BytesPerRow = 8,
            Data = new byte[] { 0, 0, 255, 0, 255, 0, 0, 0 }
        });
        accumulator.Add(new MemChunkDto
        {
            ChunkIndex = 1,
            YOffset = 1,
            Columns = 2,
            Rows = 1,
            BytesPerRow = 8,
            Data = new byte[] { 255, 0, 0, 255, 255, 255, 0, 0 }
        });
        var tiff = accumulator.BuildTiff(out var error);
        if (tiff is null)
        {
            this._callbacks.OnMemTiffCompletedAsync(new MemTiffCompletedDto { ImageIndex = 0, Error = error })
                .GetAwaiter()
                .GetResult();
            return;
        }

        this._callbacks.OnXferDoneAsync(new XferDoneDto { ImageIndex = 0, ImageInfo = info })
            .GetAwaiter()
            .GetResult();
        NativePipeClientWriter.Write(setup.NativeSink, tiff);
        this._callbacks.OnMemTiffCompletedAsync(new MemTiffCompletedDto
        {
            ImageIndex = 0,
            Format = NativeImageFormat.Tiff,
            ByteCount = tiff.Length
        }).GetAwaiter().GetResult();
        this._callbacks.OnAcquireCompletedAsync(new AcquireCompletedDto { ImageCount = 1 })
            .GetAwaiter()
            .GetResult();
    }
}

public sealed class MemoryTiffTransferIntegrationTests
{
    [Fact]
    public async Task MemTiffIsSentOverPipeAndCompletesBeforeAcquireCompleted()
    {
        var pair = InMemoryTransport.CreatePair();
        var dispatcher = new StaDispatcher();
        dispatcher.Start();

        var hostTask = AuxHostEndpoint.RunAsync(
            pair.Server,
            callbacks => new MemoryTiffFakeTwainEngine(callbacks, dispatcher),
            dispatcher,
            new HostOptions(),
            CancellationToken.None);

        var client = await TwainAuxClient.ConnectAsync(new TwainAuxClientOptions
        {
            TransportFactory = () => pair.Client,
            ConnectTimeout = TimeSpan.FromSeconds(10)
        });

        var order = new List<string>();
        client.TransferCompleted += (_, __) => { lock (order) { order.Add("transfer"); } };
        client.AcquireCompleted += (_, __) => { lock (order) { order.Add("acquire"); } };

        try
        {
            await client.AcquireAsync(new AcquireRequest { Mode = TransferMode.MemoryTiff });
            var result = client.LastTransfer;
            Assert.NotNull(result);
            Assert.Equal(TransferMode.MemoryTiff, result!.Mode);
            Assert.Equal(NativeImageFormat.Tiff, result.Format);
            Assert.NotNull(result.Data);
            Assert.NotNull(result.Image);
            Assert.Equal(2, result.Image!.Width);
            Assert.Equal(2, result.Image.Height);
            result.Image.Dispose();

            lock (order)
            {
                Assert.Equal(new[] { "transfer", "acquire" }, order);
            }
        }
        finally
        {
            await client.DisposeAsync();
        }

        var completed = await Task.WhenAny(hostTask, Task.Delay(TimeSpan.FromSeconds(10)));
        Assert.Same(hostTask, completed);
        await hostTask;
        await dispatcher.DisposeAsync();
    }
}
