using System;
using System.ComponentModel;

namespace Saraff.Twain.Aux.Composition;

/// <summary>
/// Bridges <see cref="System.ComponentModel.Component.GetService(Type)"/> (used by Saraff.Twain
/// for <c>IStreamProvider</c>/<c>IImageHandler</c>) to a Saraff.IoC container.
/// The container's built-in site does not resolve registrations, so this site is required.
/// </summary>
public sealed class AuxServiceSite : ISite
{
    private readonly IServiceProvider _services;
    private readonly IContainer? _container;

    public AuxServiceSite(IComponent component, IServiceProvider services, IContainer? container = null)
    {
        this.Component = component ?? throw new ArgumentNullException(nameof(component));
        this._services = services ?? throw new ArgumentNullException(nameof(services));
        this._container = container;
        this.DesignMode = false;
        this.Name = string.Empty;
    }

    public IComponent Component { get; }

    // Deliberately null: Component.Dispose() must not call Container.Remove(twain).
    public IContainer Container => null!;

    public bool DesignMode { get; set; }

    public string Name { get; set; }

    public object? GetService(Type serviceType)
    {
        if (serviceType == typeof(ISite))
        {
            return this;
        }

        if (serviceType == typeof(IContainer))
        {
            return this._container;
        }

        return this._services.GetService(serviceType);
    }
}
