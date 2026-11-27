using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Client;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Host;
using Saraff.Twain.Aux.Threading;
using Saraff.Twain.Aux.Transport;
using Xunit;

namespace Saraff.Twain.Aux.Tests;

internal sealed class NativeFakeTwainEngine : FakeTwainEngine
{
    public NativeFakeTwainEngine(ITwainClientCallbacks callbacks, StaDispatcher dispatcher)
        : base(callbacks, dispatcher)
    {
    }

    public override void Acquire(AcquireRequest request)
    {
        this.CheckThread();
        var bmp = CreateBmp();
        var reply = this._callbacks.OnXferDoneAsync(new XferDoneDto
        {
            ImageIndex = 0,
            ImageInfo = new ImageInfoDto { ImageWidth = 2, ImageLength = 1, BitsPerPixel = 24 }
        }).GetAwaiter().GetResult();

        if (!reply.Cancel && reply.NativeSink is not null)
        {
            using var pipe = new NamedPipeClientStream(".", reply.NativeSink.PipeName, PipeDirection.Out);
            pipe.Connect(reply.NativeSink.TimeoutMs);
            pipe.Write(bmp, 0, bmp.Length);
            pipe.Flush();
        }

        this._callbacks.OnEndXferAsync(new EndXferDto
        {
            ImageIndex = 0,
            Format = NativeImageFormat.Bmp,
            ByteCount = bmp.Length
        }).GetAwaiter().GetResult();

        this._callbacks.OnAcquireCompletedAsync(new AcquireCompletedDto { ImageCount = 1 })
            .GetAwaiter()
            .GetResult();
    }

    private static byte[] CreateBmp()
    {
        const int width = 2;
        const int height = 1;
        const int stride = 8;
        const int fileSize = 14 + 40 + stride;
        var data = new byte[fileSize];
        data[0] = (byte)'B';
        data[1] = (byte)'M';
        WriteInt32(data, 2, fileSize);
        WriteInt32(data, 10, 54);
        WriteInt32(data, 14, 40);
        WriteInt32(data, 18, width);
        WriteInt32(data, 22, height);
        WriteInt16(data, 26, 1);
        WriteInt16(data, 28, 24);
        WriteInt32(data, 34, stride);
        data[54] = 0;
        data[55] = 0;
        data[56] = 255;
        data[57] = 0;
        data[58] = 255;
        data[59] = 0;
        return data;
    }

    private static void WriteInt32(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)value;
        buffer[offset + 1] = (byte)(value >> 8);
        buffer[offset + 2] = (byte)(value >> 16);
        buffer[offset + 3] = (byte)(value >> 24);
    }

    private static void WriteInt16(byte[] buffer, int offset, short value)
    {
        buffer[offset] = (byte)value;
        buffer[offset + 1] = (byte)(value >> 8);
    }
}

public sealed class NativeTransferIntegrationTests
{
    [Fact]
    public async Task NativeAcquireAutomaticallyUsesPipeAndMaterializesImage()
    {
        var pair = InMemoryTransport.CreatePair();
        var dispatcher = new StaDispatcher();
        dispatcher.Start();

        var hostTask = AuxHostEndpoint.RunAsync(
            pair.Server,
            callbacks => new NativeFakeTwainEngine(callbacks, dispatcher),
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
            await client.AcquireAsync(new AcquireRequest
            {
                Mode = TransferMode.Native,
                Transfer = new TransferOptions { NativeFormat = NativeImageFormat.Bmp }
            });

            var result = client.LastTransfer;
            Assert.NotNull(result);
            Assert.Null(result!.Error);
            Assert.NotNull(result.Data);
            Assert.NotNull(result.Image);
            Assert.Equal(2, result.Image!.Width);
            Assert.Equal(1, result.Image.Height);
            result.Image.Dispose();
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
