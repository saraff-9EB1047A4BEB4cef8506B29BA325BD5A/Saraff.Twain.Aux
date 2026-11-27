using System;
using System.IO;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Host;

namespace Saraff.Twain.Aux.Transfers;

public sealed class TransferSession
{
    private Stream? _currentStream;
    private MemoryStream? _memoryStream;

    public NativeImageFormat Format { get; set; } = NativeImageFormat.Bmp;

    public NativeSinkDto? PendingSink { get; set; }

    public byte[]? LastNativeBytes { get; private set; }

    public FileInfoDto? LastFile { get; set; }

    public bool LastTransferUsedPipe { get; private set; }

    public long BytesWritten { get; private set; }

    public void SetMemoryStream(MemoryStream stream)
    {
        this._currentStream = stream;
        this._memoryStream = stream;
        this.LastTransferUsedPipe = false;
        this.BytesWritten = 0;
    }

    public void SetPipeStream(Stream stream)
    {
        this._currentStream = stream;
        this._memoryStream = null;
        this.LastTransferUsedPipe = true;
        this.BytesWritten = 0;
    }

    public void Complete()
    {
        var stream = this._currentStream;
        this._currentStream = null;

        if (stream is not null)
        {
            try
            {
                stream.Flush();
            }
            catch
            {
            }

            try
            {
                stream.Dispose();
            }
            catch
            {
            }
        }

        if (this._memoryStream is not null)
        {
            try
            {
                this.LastNativeBytes = this._memoryStream.ToArray();
            }
            catch
            {
                this.LastNativeBytes = null;
            }

            this._memoryStream = null;
        }

        this.PendingSink = null;
    }

    public void Reset()
    {
        this.Complete();
        this.LastNativeBytes = null;
        this.LastFile = null;
        this.BytesWritten = 0;
    }

    public void AddBytes(int count)
    {
        this.BytesWritten += count;
    }
}
