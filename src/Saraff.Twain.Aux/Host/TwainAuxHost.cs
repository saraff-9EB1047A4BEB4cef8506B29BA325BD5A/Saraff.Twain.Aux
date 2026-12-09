using System;
using System.Threading;
using System.Threading.Tasks;
using Saraff.IoC;
using Saraff.Twain;
using Saraff.Twain.Aux.Composition;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Threading;
using Saraff.Twain.Aux.Transfers;
using Saraff.Twain.Aux.Transport;

namespace Saraff.Twain.Aux.Host;

public static class TwainAuxHost
{
    public static async Task RunAsync(
        HostOptions options,
        Func<ITwainClientCallbacks, ITwainEngine> engineFactory,
        Action<ServiceContainer>? configure = null,
        CancellationToken cancellationToken = default)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        await using var transport = StdioTransport.Create();
        var dispatcher = new StaDispatcher();
        dispatcher.Start();

        var container = new ServiceContainer();
        container.RegisterInstance<HostOptions>(options);
        container.RegisterInstance<StaDispatcher>(dispatcher);
        configure?.Invoke(container);

        try
        {
            await AuxHostEndpoint.RunAsync(transport, engineFactory, dispatcher, options, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            await dispatcher.DisposeAsync().ConfigureAwait(false);
            await container.DisposeContainerAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Runs the built-in TWAIN host over stdio. The caller must provide a host executable
    /// that invokes this method.
    /// </summary>
    public static async Task RunAsync(
        HostOptions options,
        Action<ServiceContainer>? configure = null,
        CancellationToken cancellationToken = default)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        await using var transport = StdioTransport.Create();
        var dispatcher = new StaDispatcher();
        dispatcher.Start();

        var container = new ServiceContainer();
        var transfer = new TransferSession { Format = options.NativeFormat };

        container.RegisterInstance<HostOptions>(options);
        container.RegisterInstance<StaDispatcher>(dispatcher);
        container.RegisterInstance<TransferSession>(transfer);
        container.Register<IStreamProvider>(
            _ => new NamedPipeStreamProvider(transfer),
            ServiceLifetime.Transient,
            null);
        container.Register<IImageHandler>(
            _ => ImageHandlerFactory.Create(transfer.Format),
            ServiceLifetime.Transient,
            null);
        configure?.Invoke(container);

        var compressionService = new TiffCompressionService();
        CodecPluginLoader.Load(container, compressionService, options);
        container.RegisterInstance<ITiffCompressionService>(compressionService);

        Twain32? twain = null;
        try
        {
            twain = await dispatcher.InvokeAsync(() =>
            {
                var instance = new Twain32();
                if (!string.IsNullOrWhiteSpace(options.DsmPath))
                {
                    instance.DsmPath = options.DsmPath!;
                }

                instance.Site = new AuxServiceSite(instance, container, container);
                return instance;
            }).ConfigureAwait(false);

            await AuxHostEndpoint.RunAsync(
                transport,
                callbacks => dispatcher.InvokeAsync(() => new Twain32Engine(twain!, options, transfer, callbacks, dispatcher, compressionService)).GetAwaiter().GetResult(),
                dispatcher,
                options,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (twain is not null)
            {
                await dispatcher.InvokeAsync(twain.Dispose).ConfigureAwait(false);
            }

            await dispatcher.DisposeAsync().ConfigureAwait(false);
            await container.DisposeContainerAsync().ConfigureAwait(false);
        }
    }
}
