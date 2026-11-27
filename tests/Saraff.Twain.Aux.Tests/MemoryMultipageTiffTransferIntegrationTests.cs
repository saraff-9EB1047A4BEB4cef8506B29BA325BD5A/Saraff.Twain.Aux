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

internal sealed class MemoryMultipageTiffFakeTwainEngine : FakeTwainEngine
{
    public MemoryMultipageTiffFakeTwainEngine(ITwainClientCallbacks callbacks, StaDispatcher dispatcher)
        : base(callbacks, dispatcher)
    {
    }

    public override void Acquire(AcquireRequest request)
    {
        this.CheckThread();
        var info = new ImageInfoDto
        {
            ImageWidth = 2,
            ImageLength = 1,
            BitsPerPixel = 24,
            SamplesPerPixel = 3,
            Compression = 0,
            PlanarChunky = 0
        };

        using var accumulator = new MemoryMultipageTiffAccumulator(4096);
        NativeSinkDto? sink = null;
        for (var page = 0; page < 2; page++)
        {
            var setup = this._callbacks.OnSetupMemXferAsync(new SetupMemXferDto
            {
                ImageIndex = page,
                ImageInfo = info,
                BufferSize = 8
            }).GetAwaiter().GetResult();

            if (setup.Cancel || setup.NativeSink is null)
            {
                throw new InvalidOperationException("No multi-page TIFF sink.");
            }

            sink = setup.NativeSink;
            accumulator.AddPage(info, null, new[]
            {
                new MemChunkDto
                {
                    ImageIndex = page,
                    ChunkIndex = 0,
                    Columns = 2,
                    Rows = 1,
                    BytesPerRow = 6,
                    Data = new byte[] { 0, 0, 255, 0, 255, 0 }
                }
            });

            this._callbacks.OnXferDoneAsync(new XferDoneDto { ImageIndex = page, ImageInfo = info })
                .GetAwaiter()
                .GetResult();
        }

        var tiff = accumulator.Finish(out var error);
        if (tiff is null)
        {
            this._callbacks.OnMemTiffCompletedAsync(new MemTiffCompletedDto
            {
                ImageIndex = 1,
                PageCount = accumulator.PageCount,
                Error = error
            }).GetAwaiter().GetResult();
            return;
        }

        this._callbacks.OnMemMultipageTiffReadyAsync(new MemTiffReadyDto { PageCount = accumulator.PageCount })
            .GetAwaiter()
            .GetResult();
        NativePipeClientWriter.Write(sink!, tiff);
        this._callbacks.OnMemTiffCompletedAsync(new MemTiffCompletedDto
        {
            ImageIndex = 1,
            Format = NativeImageFormat.Tiff,
            ByteCount = tiff.Length,
            PageCount = accumulator.PageCount
        }).GetAwaiter().GetResult();
        this._callbacks.OnAcquireCompletedAsync(new AcquireCompletedDto { ImageCount = 2 })
            .GetAwaiter()
            .GetResult();
    }
}

public sealed class MemoryMultipageTiffTransferIntegrationTests
{
    [Fact]
    public async Task MultiPageTiffIsSentOnceAtAcquireCompleted()
    {
        var pair = InMemoryTransport.CreatePair();
        var dispatcher = new StaDispatcher();
        dispatcher.Start();

        var hostTask = AuxHostEndpoint.RunAsync(
            pair.Server,
            callbacks => new MemoryMultipageTiffFakeTwainEngine(callbacks, dispatcher),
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
            await client.AcquireAsync(new AcquireRequest { Mode = TransferMode.MemoryMultipageTiff });
            var result = client.LastTransfer;
            Assert.NotNull(result);
            Assert.Equal(TransferMode.MemoryMultipageTiff, result!.Mode);
            Assert.Equal(NativeImageFormat.Tiff, result.Format);
            Assert.Equal(2, result.PageCount);
            Assert.NotNull(result.Data);
            Assert.NotNull(result.Image);
            Assert.Equal(2, result.Image!.Width);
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
