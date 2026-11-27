using System;
using System.IO;
using System.IO.Pipes;
using Saraff.Twain;

namespace Saraff.Twain.Aux.Transfers;

/// <summary>
/// The extension point Saraff.Twain resolves through <c>Component.GetService(typeof(IStreamProvider))</c>
/// during native transfer. It connects to the client-created named pipe or falls back to memory.
/// </summary>
public sealed class NamedPipeStreamProvider : IStreamProvider
{
    private readonly TransferSession _session;

    public NamedPipeStreamProvider(TransferSession session)
    {
        this._session = session ?? throw new ArgumentNullException(nameof(session));
    }

    public Stream GetStream()
    {
        var sink = this._session.PendingSink;
        if (sink is null || string.IsNullOrWhiteSpace(sink.PipeName))
        {
            var memory = new MemoryStream();
            this._session.SetMemoryStream(memory);
            return memory;
        }

        var pipe = new NamedPipeClientStream(".", sink.PipeName, PipeDirection.Out, PipeOptions.Asynchronous);
        try
        {
            pipe.Connect(sink.TimeoutMs > 0 ? sink.TimeoutMs : 30000);
        }
        catch
        {
            pipe.Dispose();
            throw;
        }

        var counting = new CountingWriteStream(pipe, this._session);
        this._session.SetPipeStream(counting);
        return counting;
    }

    private sealed class CountingWriteStream : Stream
    {
        private readonly Stream _inner;
        private readonly TransferSession _session;

        public CountingWriteStream(Stream inner, TransferSession session)
        {
            this._inner = inner;
            this._session = session;
        }

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => this._session.BytesWritten;
            set => throw new NotSupportedException();
        }

        public override void Flush() => this._inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
        {
            this._inner.Write(buffer, offset, count);
            this._session.AddBytes(count);
        }

        public override void WriteByte(byte value)
        {
            this._inner.WriteByte(value);
            this._session.AddBytes(1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this._inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
