using System.ComponentModel;
using System.IO;
using Saraff.IoC;
using Saraff.Twain;
using Saraff.Twain.Aux.Composition;
using Xunit;

namespace Saraff.Twain.Aux.Tests;

public sealed class AuxServiceSiteTests
{
    [Fact]
    public void ResolvesServicesFromContainer()
    {
        var streamProvider = new FakeStreamProvider();
        var imageHandler = new FakeImageHandler();

        var container = new ServiceContainer();
        container.RegisterInstance<IStreamProvider>(streamProvider);
        container.RegisterInstance<IImageHandler>(imageHandler);

        var component = new Component();
        var site = new AuxServiceSite(component, container, container);
        component.Site = site;

        Assert.Same(streamProvider, component.Site.GetService(typeof(IStreamProvider)));
        Assert.Same(imageHandler, component.Site.GetService(typeof(IImageHandler)));
        Assert.Null(component.Site.GetService(typeof(string)));
        Assert.Same(site, component.Site.GetService(typeof(ISite)));
        Assert.Same(container, component.Site.GetService(typeof(IContainer)));
        Assert.Null(component.Container);
    }

    [Fact]
    public void ContainerBuiltInSiteDoesNotResolveRegistrations()
    {
        var streamProvider = new FakeStreamProvider();
        var container = new ServiceContainer();
        container.RegisterInstance<IStreamProvider>(streamProvider);

        var component = new Component();
        container.Add(component);

        Assert.NotNull(component.Site);
        Assert.Null(component.Site!.GetService(typeof(IStreamProvider)));
    }

    private sealed class FakeStreamProvider : IStreamProvider
    {
        public Stream GetStream() => new MemoryStream();
    }

    private sealed class FakeImageHandler : IImageHandler
    {
        public Stream PtrToStream(IntPtr ptr, IStreamProvider provider) => new MemoryStream();
    }
}
