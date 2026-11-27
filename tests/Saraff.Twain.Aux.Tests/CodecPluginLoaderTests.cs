using System;
using System.IO;
using Saraff.IoC;
using Saraff.Tiff.Core;
using Saraff.Twain.Aux.Host;
using Saraff.Twain.Aux.Transfers;
using Xunit;

namespace Saraff.Twain.Aux.Tests;

public sealed class CodecPluginLoaderTests
{
    [Fact]
    public void LoadsExternalCodecThroughDi()
    {
        var pluginSource = Path.Combine(AppContext.BaseDirectory, "Saraff.Twain.Aux.TestCodecPlugin.dll");
        Assert.True(File.Exists(pluginSource), "Test codec plugin was not copied to the test output.");

        var pluginDirectory = Path.Combine(Path.GetTempPath(), "Saraff.Twain.Aux.CodecTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pluginDirectory);
        File.Copy(pluginSource, Path.Combine(pluginDirectory, Path.GetFileName(pluginSource)), overwrite: true);

        try
        {
            using var container = new ServiceContainer();
            var service = new TiffCompressionService();
            var options = new HostOptions
            {
                CodecPluginDirectory = pluginDirectory,
                EnableCodecPlugins = true
            };

            var codecs = CodecPluginLoader.Load(container, service, options);

            Assert.Single(codecs);
            Assert.Equal(TiffCompression.THUNDERSCAN, codecs[0].Compression);
            Assert.Contains(service.GetSupported(), info =>
                info.Id == (int)TiffCompression.THUNDERSCAN && !info.IsBuiltIn);

            var data = new byte[] { 1, 2, 3, 4 };
            var compressed = service.Compress(TiffCompression.THUNDERSCAN, data, new TiffCodecContext());
            Assert.NotEqual(data, compressed);
            Assert.Equal(data, codecs[0].Decompress(compressed, new TiffCodecContext()));
        }
        finally
        {
            try
            {
                Directory.Delete(pluginDirectory, recursive: true);
            }
            catch
            {
            }
        }
    }
}
