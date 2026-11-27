using System;
using System.Threading;
using System.Threading.Tasks;
using StreamJsonRpc;

namespace Saraff.Twain.Aux.Rpc;

internal abstract class RpcProxyBase
{
    private readonly JsonRpc _rpc;

    protected RpcProxyBase(JsonRpc rpc)
    {
        this._rpc = rpc;
    }

    protected async Task<T> InvokeAsync<T>(string method, object request, CancellationToken cancellationToken)
    {
        try
        {
            return await this._rpc.InvokeWithCancellationAsync<T>(
                method,
                new object?[] { request },
                cancellationToken).ConfigureAwait(false);
        }
        catch (RemoteInvocationException exception)
        {
            throw RpcErrorMapper.Map(exception);
        }
    }

    protected async Task InvokeAsync(string method, object request, CancellationToken cancellationToken)
    {
        try
        {
            await this._rpc.InvokeWithCancellationAsync(
                method,
                new object?[] { request },
                cancellationToken).ConfigureAwait(false);
        }
        catch (RemoteInvocationException exception)
        {
            throw RpcErrorMapper.Map(exception);
        }
    }

    protected async Task InvokeAsync(string method, object request)
    {
        try
        {
            await this._rpc.InvokeWithCancellationAsync(
                method,
                new object?[] { request },
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (RemoteInvocationException exception)
        {
            throw RpcErrorMapper.Map(exception);
        }
    }

    protected async Task<T> InvokeAsync<T>(string method, object request)
    {
        try
        {
            return await this._rpc.InvokeWithCancellationAsync<T>(
                method,
                new object?[] { request },
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (RemoteInvocationException exception)
        {
            throw RpcErrorMapper.Map(exception);
        }
    }
}
