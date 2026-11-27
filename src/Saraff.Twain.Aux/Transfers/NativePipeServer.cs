using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Client;
using Saraff.Twain.Aux.Contracts;

namespace Saraff.Twain.Aux.Transfers;

public sealed class NativePipeServer : IAsyncDisposable
{
    private readonly NamedPipeServerStream _server;
    private readonly NativeImageFormat _format;
    private readonly long _maxBytes;
    private readonly int _timeoutMs;
    private Task<TransferResult>? _readTask;

    private NativePipeServer(
        NamedPipeServerStream server,
        NativeSinkDto sink,
        NativeImageFormat format,
        long maxBytes,
        int timeoutMs,
        bool startRead = true)
    {
        this._server = server;
        this.Sink = sink;
        this._format = format;
        this._maxBytes = maxBytes;
        this._timeoutMs = timeoutMs;
    }

    public NativeSinkDto Sink { get; }

    public Task<TransferResult>? ReadTask => this._readTask;

    public Task<TransferResult> StartRead()
    {
        if (this._readTask is null)
        {
            this._readTask = this.ReadAsync(this._format, this._maxBytes, this._timeoutMs);
        }

        return this._readTask;
    }

    public static NativePipeServer Create(
        string pipeName,
        string? hostSid,
        NativeImageFormat format,
        long maxBytes,
        int timeoutMs,
        bool startRead = true)
    {
        var current = WindowsIdentity.GetCurrent().User;
        var security = new PipeSecurity();
        if (current is not null)
        {
            security.AddAccessRule(new PipeAccessRule(current, PipeAccessRights.FullControl, AccessControlType.Allow));
        }

        if (current is not null && !string.IsNullOrWhiteSpace(hostSid) &&
            !string.Equals(hostSid, current.Value, StringComparison.OrdinalIgnoreCase))
        {
            security.AddAccessRule(new PipeAccessRule(
                new SecurityIdentifier(hostSid),
                PipeAccessRights.ReadWrite,
                AccessControlType.Allow));
        }

#if NET8_0_OR_GREATER
        var server = NamedPipeServerStreamAcl.Create(
            pipeName,
            PipeDirection.In,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            0,
            0,
            security);
#else
        var server = new NamedPipeServerStream(
            pipeName,
            PipeDirection.In,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            0,
            0,
            security);
#endif

        var sink = new NativeSinkDto { PipeName = pipeName, Format = format, TimeoutMs = timeoutMs };
        var instance = new NativePipeServer(server, sink, format, maxBytes, timeoutMs);
        if (startRead)
        {
            instance.StartRead();
        }

        return instance;
    }

    public ValueTask DisposeAsync()
    {
        this._server.Dispose();
        return default;
    }

    private async Task<TransferResult> ReadAsync(NativeImageFormat format, long maxBytes, int timeoutMs)
    {
        using var timeout = new CancellationTokenSource(Math.Max(1000, timeoutMs));
        try
        {
            await this._server.WaitForConnectionAsync(timeout.Token).ConfigureAwait(false);

            if (format == NativeImageFormat.Bmp)
            {
                var header = new byte[14];
                await ReadExactAsync(header, 0, header.Length, timeout.Token).ConfigureAwait(false);
                if (header[0] != (byte)'B' || header[1] != (byte)'M')
                {
                    throw new InvalidDataException("Native transfer did not produce a BMP stream.");
                }

                var fileSize = BitConverter.ToInt32(header, 2);
                if (fileSize < 14 || fileSize > maxBytes)
                {
                    throw new InvalidDataException("Invalid native BMP size: " + fileSize + ".");
                }

                var data = new byte[fileSize];
                Buffer.BlockCopy(header, 0, data, 0, header.Length);
                await ReadExactAsync(data, header.Length, fileSize - header.Length, timeout.Token).ConfigureAwait(false);
                return new TransferResult
                {
                    Mode = TransferMode.Native,
                    Format = NativeImageFormat.Bmp,
                    Data = data,
                    Image = ImageDataMaterializer.TryCreateImage(data)
                };
            }

            using var stream = new MemoryStream();
            var buffer = new byte[81920];
            while (true)
            {
                var read = await this._server.ReadAsync(buffer, 0, buffer.Length, timeout.Token).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                if (stream.Length + read > maxBytes)
                {
                    throw new InvalidDataException("Native TIFF exceeds the configured size limit.");
                }

                stream.Write(buffer, 0, read);
            }

            var tiff = stream.ToArray();
            return new TransferResult
            {
                Mode = TransferMode.Native,
                Format = NativeImageFormat.Tiff,
                Data = tiff,
                Image = ImageDataMaterializer.TryCreateImage(tiff)
            };
        }
        catch
        {
            throw;
        }
    }

    private async Task ReadExactAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < count)
        {
            var read = await this._server.ReadAsync(buffer, offset + total, count - total, cancellationToken)
                .ConfigureAwait(false);
            if (read == 0)
            {
                throw new EndOfStreamException("Unexpected end of native transfer stream.");
            }

            total += read;
        }
    }
}
