using System.Threading.Tasks;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Rpc;
using StreamJsonRpc;

namespace Saraff.Twain.Aux.Host;

internal sealed class JsonRpcClientCallbacks : RpcProxyBase, ITwainClientCallbacks
{
    public JsonRpcClientCallbacks(JsonRpc rpc)
        : base(rpc)
    {
    }

    public Task<XferDoneReply> OnXferDoneAsync(XferDoneDto dto)
        => this.InvokeAsync<XferDoneReply>(nameof(ITwainClientCallbacks.OnXferDoneAsync), dto);

    public Task<EventReply> OnEndXferAsync(EndXferDto dto)
        => this.InvokeAsync<EventReply>(nameof(ITwainClientCallbacks.OnEndXferAsync), dto);

    public Task<SetupMemXferReply> OnSetupMemXferAsync(SetupMemXferDto dto)
        => this.InvokeAsync<SetupMemXferReply>(nameof(ITwainClientCallbacks.OnSetupMemXferAsync), dto);

    public Task<EventReply> OnMemXferAsync(MemChunkDto dto)
        => this.InvokeAsync<EventReply>(nameof(ITwainClientCallbacks.OnMemXferAsync), dto);

    public Task OnMemTiffCompletedAsync(MemTiffCompletedDto dto)
        => this.InvokeAsync(nameof(ITwainClientCallbacks.OnMemTiffCompletedAsync), dto);

    public Task OnMemMultipageTiffReadyAsync(MemTiffReadyDto dto)
        => this.InvokeAsync(nameof(ITwainClientCallbacks.OnMemMultipageTiffReadyAsync), dto);

    public Task<SetupFileXferReply> OnSetupFileXferAsync(SetupFileXferDto dto)
        => this.InvokeAsync<SetupFileXferReply>(nameof(ITwainClientCallbacks.OnSetupFileXferAsync), dto);

    public Task<EventReply> OnFileXferAsync(FileXferDto dto)
        => this.InvokeAsync<EventReply>(nameof(ITwainClientCallbacks.OnFileXferAsync), dto);

    public Task OnTwainStateChangedAsync(TwainStateDto dto)
        => this.InvokeAsync(nameof(ITwainClientCallbacks.OnTwainStateChangedAsync), dto);

    public Task OnAcquireCompletedAsync(AcquireCompletedDto dto)
        => this.InvokeAsync(nameof(ITwainClientCallbacks.OnAcquireCompletedAsync), dto);

    public Task OnAcquireErrorAsync(AcquireErrorDto dto)
        => this.InvokeAsync(nameof(ITwainClientCallbacks.OnAcquireErrorAsync), dto);

    public Task OnDeviceEventAsync(DeviceEventDto dto)
        => this.InvokeAsync(nameof(ITwainClientCallbacks.OnDeviceEventAsync), dto);

    public Task OnLogAsync(LogDto dto)
        => this.InvokeAsync(nameof(ITwainClientCallbacks.OnLogAsync), dto);
}
