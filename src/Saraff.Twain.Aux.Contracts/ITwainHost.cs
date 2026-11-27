using System.Threading;
using System.Threading.Tasks;

namespace Saraff.Twain.Aux.Contracts;

public interface ITwainHost
{
    Task<HostInfo> HelloAsync(HelloRequest request, CancellationToken cancellationToken);

    Task OpenDsmAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task CloseDsmAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task<SourceInfo[]> GetSourcesAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task<int> GetDefaultSourceAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task SetDefaultSourceAsync(SetSourceRequest request, CancellationToken cancellationToken);

    Task<bool> SelectSourceAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task<bool> OpenDataSourceAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task<bool> CloseDataSourceAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task<CapabilityValue> GetCapabilityAsync(CapabilityRequest request, CancellationToken cancellationToken);

    Task SetCapabilityAsync(SetCapabilityRequest request, CancellationToken cancellationToken);

    Task ResetCapabilityAsync(CapabilityRequest request, CancellationToken cancellationToken);

    Task ResetAllCapabilitiesAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task<int> IsCapabilitySupportedAsync(CapabilityRequest request, CancellationToken cancellationToken);

    Task AcquireAsync(AcquireRequest request, CancellationToken cancellationToken);

    Task CancelAcquireAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task<ImageInfoDto> GetImageInfoAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task<ExtImageInfoDto[]> GetExtImageInfoAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task<string> GetSourceProductNameAsync(SourceIndexRequest request, CancellationToken cancellationToken);

    Task<SourceIdentityDto> GetSourceIdentityAsync(SourceIndexRequest request, CancellationToken cancellationToken);

    Task<bool> GetIsSourceTwain2CompatibleAsync(SourceIndexRequest request, CancellationToken cancellationToken);

    Task<byte[]> GetImageBytesAsync(ImageIndexRequest request, CancellationToken cancellationToken);

    Task<FileInfoDto> GetImageFileAsync(ImageIndexRequest request, CancellationToken cancellationToken);

    Task<ColorPaletteDto> GetPaletteAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task<ColorPaletteDto> GetDefaultPaletteAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task SetPaletteAsync(SetPaletteRequest request, CancellationToken cancellationToken);

    Task ResetPaletteAsync(SetPaletteRequest request, CancellationToken cancellationToken);

    Task<HostState> GetStateAsync(EmptyRequest request, CancellationToken cancellationToken);

    Task ShutdownAsync(EmptyRequest request, CancellationToken cancellationToken);
}

public interface ITwainClientCallbacks
{
    Task<XferDoneReply> OnXferDoneAsync(XferDoneDto dto);

    Task<EventReply> OnEndXferAsync(EndXferDto dto);

    Task<SetupMemXferReply> OnSetupMemXferAsync(SetupMemXferDto dto);

    Task<EventReply> OnMemXferAsync(MemChunkDto dto);

    Task OnMemTiffCompletedAsync(MemTiffCompletedDto dto);

    Task OnMemMultipageTiffReadyAsync(MemTiffReadyDto dto);

    Task<SetupFileXferReply> OnSetupFileXferAsync(SetupFileXferDto dto);

    Task<EventReply> OnFileXferAsync(FileXferDto dto);

    Task OnTwainStateChangedAsync(TwainStateDto dto);

    Task OnAcquireCompletedAsync(AcquireCompletedDto dto);

    Task OnAcquireErrorAsync(AcquireErrorDto dto);

    Task OnDeviceEventAsync(DeviceEventDto dto);

    Task OnLogAsync(LogDto dto);
}
