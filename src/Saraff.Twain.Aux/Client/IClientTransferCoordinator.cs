using System.Threading.Tasks;

namespace Saraff.Twain.Aux.Client;

internal interface IClientTransferCoordinator
{
    Task OnXferDoneAsync(XferDoneEventArgs args);

    Task OnEndXferAsync(EndXferEventArgs args);

    Task OnSetupMemXferAsync(SetupMemXferEventArgs args);

    Task OnMemXferAsync(MemXferEventArgs args);

    Task OnSetupFileXferAsync(SetupFileXferEventArgs args);

    Task OnFileXferAsync(FileXferEventArgs args);
}
