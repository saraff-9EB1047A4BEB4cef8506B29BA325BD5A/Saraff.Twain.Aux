using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Client;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Host;
using Saraff.Twain.Aux.Threading;
using Saraff.Twain.Aux.Transport;
using Xunit;

namespace Saraff.Twain.Aux.Tests;

internal sealed class MemoryFakeTwainEngine : FakeTwainEngine
{
    public MemoryFakeTwainEngine(ITwainClientCallbacks callbacks, StaDispatcher dispatcher)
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
            Compression = 0
        };

        this._callbacks.OnSetupMemXferAsync(new SetupMemXferDto
        {
            ImageIndex = 0,
            ImageInfo = info,
            BufferSize = 8
        }).GetAwaiter().GetResult();

        this._callbacks.OnMemXferAsync(new MemChunkDto
        {
            ImageIndex = 0,
            ChunkIndex = 0,
            Columns = 2,
            Rows = 1,
            BytesPerRow = 8,
            Data = TestImages.CreateBmpPixels()
        }).GetAwaiter().GetResult();

        this._callbacks.OnXferDoneAsync(new XferDoneDto { ImageIndex = 0, ImageInfo = info })
            .GetAwaiter()
            .GetResult();

        this._callbacks.OnAcquireCompletedAsync(new AcquireCompletedDto { ImageCount = 1 })
            .GetAwaiter()
            .GetResult();
    }
}

internal sealed class MemFileFakeTwainEngine : FakeTwainEngine
{
    public MemFileFakeTwainEngine(ITwainClientCallbacks callbacks, StaDispatcher dispatcher)
        : base(callbacks, dispatcher)
    {
    }

    public override void Acquire(AcquireRequest request)
    {
        this.CheckThread();
        var info = new ImageInfoDto { ImageWidth = 2, ImageLength = 1, BitsPerPixel = 24 };
        var data = TestImages.CreateBmp();
        this._callbacks.OnSetupMemXferAsync(new SetupMemXferDto { ImageIndex = 0, ImageInfo = info, BufferSize = (uint)data.Length })
            .GetAwaiter().GetResult();
        this._callbacks.OnMemXferAsync(new MemChunkDto { ImageIndex = 0, ChunkIndex = 0, Data = data })
            .GetAwaiter().GetResult();
        this._callbacks.OnXferDoneAsync(new XferDoneDto { ImageIndex = 0, ImageInfo = info })
            .GetAwaiter().GetResult();
        this._callbacks.OnAcquireCompletedAsync(new AcquireCompletedDto { ImageCount = 1 })
            .GetAwaiter().GetResult();
    }
}

internal sealed class FileFakeTwainEngine : FakeTwainEngine
{
    public FileFakeTwainEngine(ITwainClientCallbacks callbacks, StaDispatcher dispatcher)
        : base(callbacks, dispatcher)
    {
    }

    public override void Acquire(AcquireRequest request)
    {
        this.CheckThread();
        var setup = this._callbacks.OnSetupFileXferAsync(new SetupFileXferDto { ImageIndex = 0 })
            .GetAwaiter()
            .GetResult();

        if (!setup.Cancel && !string.IsNullOrWhiteSpace(setup.FileName))
        {
            var path = setup.FileName!;
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var data = TestImages.CreateBmp();
            File.WriteAllBytes(path, data);
            this._callbacks.OnFileXferAsync(new FileXferDto
            {
                ImageIndex = 0,
                FileName = path,
                Format = "Bmp",
                Size = data.Length
            }).GetAwaiter().GetResult();
        }

        this._callbacks.OnAcquireCompletedAsync(new AcquireCompletedDto { ImageCount = 1 })
            .GetAwaiter()
            .GetResult();
    }
}

public sealed class TransferIntegrationTests
{
    [Fact]
    public async Task MemoryTransferIsAssembledAutomatically()
    {
        var pair = InMemoryTransport.CreatePair();
        var dispatcher = new StaDispatcher();
        dispatcher.Start();

        var hostTask = AuxHostEndpoint.RunAsync(
            pair.Server,
            callbacks => new MemoryFakeTwainEngine(callbacks, dispatcher),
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
            await client.AcquireAsync(new AcquireRequest { Mode = TransferMode.Memory });
            var result = client.LastTransfer;
            Assert.NotNull(result);
            Assert.Null(result!.Error);
            Assert.NotNull(result.Image);
            Assert.Equal(2, result.Image!.Width);
            result.Image.Dispose();
        }
        finally
        {
            await client.DisposeAsync();
        }

        await WaitForHostAsync(hostTask);
        await dispatcher.DisposeAsync();
    }

    [Fact]
    public async Task FileTransferIsReadAndDeletedAutomatically()
    {
        var pair = InMemoryTransport.CreatePair();
        var dispatcher = new StaDispatcher();
        dispatcher.Start();

        var hostTask = AuxHostEndpoint.RunAsync(
            pair.Server,
            callbacks => new FileFakeTwainEngine(callbacks, dispatcher),
            dispatcher,
            new HostOptions(),
            CancellationToken.None);

        var client = await TwainAuxClient.ConnectAsync(new TwainAuxClientOptions
        {
            TransportFactory = () => pair.Client,
            ConnectTimeout = TimeSpan.FromSeconds(10),
            DeleteTransferredFiles = true
        });

        try
        {
            await client.AcquireAsync(new AcquireRequest { Mode = TransferMode.File });
            var result = client.LastTransfer;
            Assert.NotNull(result);
            Assert.Null(result!.Error);
            Assert.NotNull(result.Image);
            Assert.Equal(2, result.Image!.Width);
            Assert.NotNull(result.FilePath);
            Assert.False(File.Exists(result.FilePath));
            result.Image.Dispose();
        }
        finally
        {
            await client.DisposeAsync();
        }

        await WaitForHostAsync(hostTask);
        await dispatcher.DisposeAsync();
    }

    [Fact]
    public async Task MemFileTransferIsSavedAndMaterialized()
    {
        var pair = InMemoryTransport.CreatePair();
        var dispatcher = new StaDispatcher();
        dispatcher.Start();

        var hostTask = AuxHostEndpoint.RunAsync(
            pair.Server,
            callbacks => new MemFileFakeTwainEngine(callbacks, dispatcher),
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
            await client.AcquireAsync(new AcquireRequest { Mode = TransferMode.MemFile });
            var result = client.LastTransfer;
            Assert.NotNull(result);
            Assert.True(result!.IsMemFile);
            Assert.NotNull(result.FilePath);
            Assert.True(File.Exists(result.FilePath));
            Assert.NotNull(result.Image);
            Assert.Equal(2, result.Image!.Width);
            result.Image.Dispose();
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
