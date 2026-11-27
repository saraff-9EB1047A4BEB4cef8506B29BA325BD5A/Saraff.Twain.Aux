using System.Threading;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Contracts;
using StreamJsonRpc;

namespace Saraff.Twain.Aux.Client;

internal sealed class JsonRpcHostProxy : Rpc.RpcProxyBase, ITwainHost
{
    public JsonRpcHostProxy(JsonRpc rpc)
        : base(rpc)
    {
    }

    public Task<HostInfo> HelloAsync(HelloRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<HostInfo>(nameof(ITwainHost.HelloAsync), request, cancellationToken);

    public Task OpenDsmAsync(EmptyRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync(nameof(ITwainHost.OpenDsmAsync), request, cancellationToken);

    public Task CloseDsmAsync(EmptyRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync(nameof(ITwainHost.CloseDsmAsync), request, cancellationToken);

    public Task<SourceInfo[]> GetSourcesAsync(EmptyRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<SourceInfo[]>(nameof(ITwainHost.GetSourcesAsync), request, cancellationToken);

    public Task<int> GetDefaultSourceAsync(EmptyRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<int>(nameof(ITwainHost.GetDefaultSourceAsync), request, cancellationToken);

    public Task SetDefaultSourceAsync(SetSourceRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync(nameof(ITwainHost.SetDefaultSourceAsync), request, cancellationToken);

    public Task<bool> SelectSourceAsync(EmptyRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<bool>(nameof(ITwainHost.SelectSourceAsync), request, cancellationToken);

    public Task<bool> OpenDataSourceAsync(EmptyRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<bool>(nameof(ITwainHost.OpenDataSourceAsync), request, cancellationToken);

    public Task<bool> CloseDataSourceAsync(EmptyRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<bool>(nameof(ITwainHost.CloseDataSourceAsync), request, cancellationToken);

    public Task<CapabilityValue> GetCapabilityAsync(CapabilityRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<CapabilityValue>(nameof(ITwainHost.GetCapabilityAsync), request, cancellationToken);

    public Task SetCapabilityAsync(SetCapabilityRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync(nameof(ITwainHost.SetCapabilityAsync), request, cancellationToken);

    public Task ResetCapabilityAsync(CapabilityRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync(nameof(ITwainHost.ResetCapabilityAsync), request, cancellationToken);

    public Task ResetAllCapabilitiesAsync(EmptyRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync(nameof(ITwainHost.ResetAllCapabilitiesAsync), request, cancellationToken);

    public Task<int> IsCapabilitySupportedAsync(CapabilityRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<int>(nameof(ITwainHost.IsCapabilitySupportedAsync), request, cancellationToken);

    public Task AcquireAsync(AcquireRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync(nameof(ITwainHost.AcquireAsync), request, cancellationToken);

    public Task CancelAcquireAsync(EmptyRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync(nameof(ITwainHost.CancelAcquireAsync), request, cancellationToken);

    public Task<ImageInfoDto> GetImageInfoAsync(EmptyRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<ImageInfoDto>(nameof(ITwainHost.GetImageInfoAsync), request, cancellationToken);

    public Task<ExtImageInfoDto[]> GetExtImageInfoAsync(EmptyRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<ExtImageInfoDto[]>(nameof(ITwainHost.GetExtImageInfoAsync), request, cancellationToken);

    public Task<string> GetSourceProductNameAsync(SourceIndexRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<string>(nameof(ITwainHost.GetSourceProductNameAsync), request, cancellationToken);

    public Task<SourceIdentityDto> GetSourceIdentityAsync(SourceIndexRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<SourceIdentityDto>(nameof(ITwainHost.GetSourceIdentityAsync), request, cancellationToken);

    public Task<bool> GetIsSourceTwain2CompatibleAsync(SourceIndexRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<bool>(nameof(ITwainHost.GetIsSourceTwain2CompatibleAsync), request, cancellationToken);

    public Task<byte[]> GetImageBytesAsync(ImageIndexRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<byte[]>(nameof(ITwainHost.GetImageBytesAsync), request, cancellationToken);

    public Task<FileInfoDto> GetImageFileAsync(ImageIndexRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<FileInfoDto>(nameof(ITwainHost.GetImageFileAsync), request, cancellationToken);

    public Task<ColorPaletteDto> GetPaletteAsync(EmptyRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<ColorPaletteDto>(nameof(ITwainHost.GetPaletteAsync), request, cancellationToken);

    public Task<ColorPaletteDto> GetDefaultPaletteAsync(EmptyRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<ColorPaletteDto>(nameof(ITwainHost.GetDefaultPaletteAsync), request, cancellationToken);

    public Task SetPaletteAsync(SetPaletteRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync(nameof(ITwainHost.SetPaletteAsync), request, cancellationToken);

    public Task ResetPaletteAsync(SetPaletteRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync(nameof(ITwainHost.ResetPaletteAsync), request, cancellationToken);

    public Task<HostState> GetStateAsync(EmptyRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync<HostState>(nameof(ITwainHost.GetStateAsync), request, cancellationToken);

    public Task ShutdownAsync(EmptyRequest request, CancellationToken cancellationToken)
        => this.InvokeAsync(nameof(ITwainHost.ShutdownAsync), request, cancellationToken);
}
