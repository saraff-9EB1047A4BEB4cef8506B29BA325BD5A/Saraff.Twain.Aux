using System.Threading.Tasks;
using Saraff.IoC;

namespace Saraff.Twain.Aux.Composition;

internal static class ServiceContainerExtensions
{
    public static ValueTask DisposeContainerAsync(this ServiceContainer container)
    {
#if NETFRAMEWORK
        // A Saraff.IoC 2.0.0 assembly in the GAC can shadow the netstandard2.0 asset.
        // The GAC build has Dispose() but not DisposeAsync(), so use the synchronous path.
        container.Dispose();
        return default;
#else
        return container.DisposeAsync();
#endif
    }
}
