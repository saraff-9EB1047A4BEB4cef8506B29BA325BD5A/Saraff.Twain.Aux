using System.Threading.Tasks;
using Saraff.Twain.Aux.Contracts;

namespace Saraff.Twain.Aux.Client;

internal interface IClientTransferCoordinator
{
    Task OnXferDoneAsync(XferDoneEventArgs args);

    Task OnEndXferAsync(EndXferEventArgs args);

    Task OnSetupMemXferAsync(SetupMemXferEventArgs args);

    Task OnMemXferAsync(MemXferEventArgs args);

    Task OnMemTiffCompletedAsync(MemTiffCompletedDto dto);

    Task OnMemMultipageTiffReadyAsync(MemTiffReadyDto dto);

    Task OnAcquireCompletedAsync(AcquireCompletedDto dto);

    Task OnSetupFileXferAsync(SetupFileXferEventArgs args);

    Task OnFileXferAsync(FileXferEventArgs args);
}
