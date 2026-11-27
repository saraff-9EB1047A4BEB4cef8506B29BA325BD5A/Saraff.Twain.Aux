using System;
using StreamJsonRpc;

namespace Saraff.Twain.Aux.Rpc;

public sealed class TwainRemoteException : Exception
{
    public TwainRemoteException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }

    public string? RemoteTypeName { get; set; }
}

internal static class RpcErrorMapper
{
    public static TwainRemoteException Map(RemoteInvocationException exception)
    {
        var message = exception.Message;
        return new TwainRemoteException(message, exception);
    }
}
