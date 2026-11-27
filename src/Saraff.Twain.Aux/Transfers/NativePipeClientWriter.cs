using System;
using System.IO.Pipes;
using Saraff.Twain.Aux.Contracts;

namespace Saraff.Twain.Aux.Transfers;

/// <summary>
/// Host-side writer for a client-created named pipe sink.
/// </summary>
public static class NativePipeClientWriter
{
    public static void Write(NativeSinkDto sink, byte[] data)
    {
        if (sink is null)
        {
            throw new ArgumentNullException(nameof(sink));
        }

        if (data is null)
        {
            throw new ArgumentNullException(nameof(data));
        }

        using var pipe = new NamedPipeClientStream(".", sink.PipeName, PipeDirection.Out, PipeOptions.Asynchronous);
        pipe.Connect(sink.TimeoutMs > 0 ? sink.TimeoutMs : 30000);
        var offset = 0;
        while (offset < data.Length)
        {
            var block = Math.Min(65536, data.Length - offset);
            pipe.Write(data, offset, block);
            offset += block;
        }

        pipe.Flush();
    }
}
