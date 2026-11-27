using System;
using System.IO;
using System.Linq;
using Saraff.IoC;
using Saraff.Tiff.Core;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Host;
using Saraff.Twain.Aux.Transfers;
using Xunit;

namespace Saraff.Twain.Aux.Tests;

public sealed class JpegCodecPluginTests
{
    [Fact]
    public void LoadsJpegPluginAndCompressesTiff()
    {
        var pluginSource = Path.Combine(AppContext.BaseDirectory, "Saraff.Twain.Aux.Sample.CodecPlugin.dll");
        var libTiffSource = Path.Combine(AppContext.BaseDirectory, "BitMiracle.LibTiff.NET.dll");
        Assert.True(File.Exists(pluginSource), "JPEG plugin was not copied to the test output.");
        Assert.True(File.Exists(libTiffSource), "LibTiff dependency was not copied to the test output.");

        var pluginDirectory = Path.Combine(Path.GetTempPath(), "Saraff.Twain.Aux.JpegTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pluginDirectory);
        File.Copy(pluginSource, Path.Combine(pluginDirectory, Path.GetFileName(pluginSource)), overwrite: true);
        File.Copy(libTiffSource, Path.Combine(pluginDirectory, Path.GetFileName(libTiffSource)), overwrite: true);

        try
        {
            using var container = new ServiceContainer();
            var service = new TiffCompressionService();
            CodecPluginLoader.Load(container, service, new HostOptions
            {
                CodecPluginDirectory = pluginDirectory,
                EnableCodecPlugins = true
            });

            var jpeg = service.GetSupported().Single(item => item.Id == (int)TiffCompression.JPEG);
            Assert.False(jpeg.IsBuiltIn);

            var info = new ImageInfoDto
            {
                ImageWidth = 2,
                ImageLength = 2,
                BitsPerPixel = 24,
                SamplesPerPixel = 3,
                Compression = 0,
                PlanarChunky = 0
            };
            var accumulator = new MemoryTiffAccumulator(info, null, 4096, TiffCompression.JPEG, service);
            Assert.True(accumulator.Add(new MemChunkDto
            {
                Columns = 2,
                Rows = 1,
                BytesPerRow = 6,
                Data = new byte[] { 0, 0, 255, 0, 255, 0 }
            }));
            Assert.True(accumulator.Add(new MemChunkDto
            {
                YOffset = 1,
                Columns = 2,
                Rows = 1,
                BytesPerRow = 6,
                Data = new byte[] { 255, 0, 0, 255, 255, 255 }
            }));

            var tiff = accumulator.BuildTiff(out var error);
            Assert.Null(error);
            Assert.NotNull(tiff);

            using var image = System.Drawing.Image.FromStream(new MemoryStream(tiff!));
            Assert.Equal(2, image.Width);
            Assert.Equal(2, image.Height);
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
