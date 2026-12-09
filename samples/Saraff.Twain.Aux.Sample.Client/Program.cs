using System;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Client;
using Saraff.Twain.Aux.Contracts;

namespace Saraff.Twain.Aux.Sample.Client;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var options = Parse(args);
        if (!File.Exists(options.HostPath) && !Directory.Exists(options.HostPath))
        {
            Console.Error.WriteLine("Host executable/directory not found: " + options.HostPath);
            return 2;
        }

        await using var client = await TwainAuxClient.ConnectAsync(new TwainAuxClientOptions
        {
            HostPath = options.HostPath,
            ConnectTimeout = TimeSpan.FromSeconds(15),
            LaunchMode = options.Impersonate ? HostLaunchMode.InteractiveUser : HostLaunchMode.Auto
        });

        Console.WriteLine("Connected to host");
        Console.WriteLine("Protocol:          " + client.Info.ProtocolVersion);
        Console.WriteLine("Aux version:       " + client.Info.AuxVersion);
        Console.WriteLine("TWAIN package:     " + client.Info.TwainPackageVersion);
        Console.WriteLine("TWAIN assembly:    " + client.Info.TwainAssemblyVersion);
        Console.WriteLine("Bitness:           " + client.Info.Bitness);
        Console.WriteLine("DsmPath:           " + (client.Info.DsmPath ?? "<default>"));
        Console.WriteLine("Features:          " + client.Info.Features);
        Console.WriteLine("TIFF codecs:       " + string.Join(", ", client.Info.TiffCompressions.Select(item => item.Name)));

        if (options.Command == "list")
        {
            return await ListSourcesAsync(client, options);
        }

        if (options.Command == "scan")
        {
            return await ScanAsync(client, options);
        }

        if (options.Command == "cameras")
        {
            return await ListCamerasAsync(client, options);
        }

        var state = await client.GetStateAsync();
        Console.WriteLine("DSM open:          " + state.IsDsmOpen);
        Console.WriteLine("Source open:       " + state.IsSourceOpen);
        return 0;
    }

    private static async Task<int> ListSourcesAsync(TwainAuxClient client, Options options)
    {
        await client.OpenDsmAsync();
        try
        {
            var sources = await client.GetSourcesAsync();
            Console.WriteLine("Sources: " + sources.Length);
            foreach (var source in sources)
            {
                Console.WriteLine("  [" + source.Index + "] " + source.ProductName +
                                  " (TWAIN 2: " + source.IsTwain2Compatible + ")");
            }

            return 0;
        }
        finally
        {
            await client.CloseDsmAsync();
        }
    }

    private static async Task<int> ScanAsync(TwainAuxClient client, Options options)
    {
        var errors = 0;
        client.AcquireError += (_, args) =>
        {
            errors++;
            Console.Error.WriteLine("Acquire error: " + args.Error.Type + ": " + args.Error.Message);
        };
        client.AcquireCompleted += (_, args) =>
            Console.WriteLine("Acquire completed, images: " + args.ImageCount);
        client.TransferCompleted += (_, result) =>
        {
            if (result.Error is not null)
            {
                Console.Error.WriteLine("Transfer error: " + result.Error);
            }
        };

        await client.OpenDsmAsync();
        try
        {
            try
            {
                await client.Host.SetDefaultSourceAsync(new SetSourceRequest { Index = options.Source }, default);
                if (!await client.OpenDataSourceAsync())
                {
                    Console.Error.WriteLine("Failed to open data source " + options.Source + ".");
                    return 3;
                }
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("Source setup failed: " + exception.Message);
                return 7;
            }

            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
                try
                {
                    await client.AcquireAsync(new AcquireRequest
                    {
                        Mode = options.Mode,
                        ShowUI = options.ShowUI,
                        Transfer = new TransferOptions
                        {
                            NativeFormat = options.Format,
                            TiffCompression = options.Compression,
                            TransferDirectory = options.OutputDirectory
                        }
                    }, timeout.Token);
                }
                catch (Exception exception)
                {
                    Console.Error.WriteLine("Acquire failed: " + exception.Message);
                    return 6;
                }

                var result = client.LastTransfer;
                if (result is null)
                {
                    Console.Error.WriteLine("No transfer result was produced.");
                    return 4;
                }

                if (result.Error is not null)
                {
                    Console.Error.WriteLine("Transfer failed: " + result.Error);
                }

                Console.WriteLine("Transfer: mode=" + result.Mode + " format=" + result.Format +
                                  " pages=" + result.PageCount +
                                  " bytes=" + (result.Data?.LongLength ?? 0) +
                                  " file=" + (result.FilePath ?? "<none>"));
                if (result.Image is not null)
                {
                    Console.WriteLine("Image: " + result.Image.Width + "x" + result.Image.Height);
                }

                if (options.OutputPath is not null)
                {
                    Save(result, options.OutputPath);
                    Console.WriteLine("Saved to: " + options.OutputPath);
                }

                result.Image?.Dispose();
                return errors == 0 ? 0 : 5;
            }
            finally
            {
                await client.CloseDataSourceAsync();
            }
        }
        finally
        {
            await client.CloseDsmAsync();
        }
    }

    private static async Task<int> ListCamerasAsync(TwainAuxClient client, Options options)
    {
        await client.OpenDsmAsync();
        try
        {
            try
            {
                await client.Host.SetDefaultSourceAsync(new SetSourceRequest { Index = options.Source }, default);
                if (!await client.OpenDataSourceAsync())
                {
                    Console.Error.WriteLine("Failed to open data source " + options.Source + ".");
                    return 3;
                }
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("Source setup failed: " + exception.Message);
                return 7;
            }

            try
            {
                if (!await client.IsFileSystemSupportedAsync())
                {
                    Console.WriteLine("File system: not supported by this source.");
                    return 0;
                }

                await client.ChangeFileSystemDirectoryAsync("/");
                var cameras = await client.GetFileSystemCamerasAsync();
                Console.WriteLine("Cameras: " + cameras.Length);
                foreach (var camera in cameras)
                {
                    Console.WriteLine("  " + camera.Path + " (type " + camera.FileType +
                                      ", mask 0x" + camera.DeviceGroupMask.ToString("X") + ")");
                }

                if (cameras.Length == 0)
                {
                    return 0;
                }

                await client.ChangeFileSystemDirectoryAsync(cameras[0].Path);
                var info = await client.GetFileSystemInfoAsync(cameras[0].Path);
                if (info is not null)
                {
                    Console.WriteLine("Selected camera: " + info.Path +
                                      " files=" + info.NumberOfFiles +
                                      " free=" + info.FreeSpace);
                }

                var entries = await client.GetFileSystemEntriesAsync();
                Console.WriteLine("Entries: " + entries.Length);
                foreach (var entry in entries)
                {
                    Console.WriteLine("  " + entry.Path + " (" + entry.FileType + ", " + entry.Size + " bytes)");
                }

                return 0;
            }
            finally
            {
                await client.CloseDataSourceAsync();
            }
        }
        finally
        {
            await client.CloseDsmAsync();
        }
    }

    private static void Save(TransferResult result, string path)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (result.Data is not null)
        {
            File.WriteAllBytes(path, result.Data);
            return;
        }

        if (result.Image is not null)
        {
            result.Image.Save(path, ImageFormat.Png);
            return;
        }

        if (result.FilePath is not null && File.Exists(result.FilePath))
        {
            File.Copy(result.FilePath, path, overwrite: true);
        }
    }

    private static Options Parse(string[] args)
    {
        var options = new Options();
        for (var index = 0; index < args.Length; index++)
        {
            var arg = args[index];
            switch (arg)
            {
                case "--list":
                    options.Command = "list";
                    break;
                case "--scan":
                    options.Command = "scan";
                    break;
                case "--cameras":
                    options.Command = "cameras";
                    break;
                case "--source":
                    options.Source = int.Parse(args[++index]);
                    break;
                case "--mode":
                    options.Mode = ParseMode(args[++index]);
                    break;
                case "--format":
                    options.Format = ParseFormat(args[++index]);
                    break;
                case "--compression":
                    options.Compression = args[++index];
                    break;
                case "--no-ui":
                    options.ShowUI = false;
                    break;
                case "--impersonate":
                    options.Impersonate = true;
                    break;
                case "--output":
                    options.OutputPath = args[++index];
                    break;
                case "--output-dir":
                    options.OutputDirectory = args[++index];
                    break;
                default:
                    if (!arg.StartsWith("-", StringComparison.Ordinal))
                    {
                        options.HostPath = arg;
                    }

                    break;
            }
        }

        return options;
    }

    private static TransferMode ParseMode(string value) => value.ToLowerInvariant() switch
    {
        "native" => TransferMode.Native,
        "memory" => TransferMode.Memory,
        "memtiff" or "tiff" => TransferMode.MemoryTiff,
        "multipagetiff" or "memtiffmulti" => TransferMode.MemoryMultipageTiff,
        "memfile" => TransferMode.MemFile,
        "file" => TransferMode.File,
        _ => TransferMode.Native
    };

    private static NativeImageFormat ParseFormat(string value) => value.Equals("tiff", StringComparison.OrdinalIgnoreCase)
        ? NativeImageFormat.Tiff
        : NativeImageFormat.Bmp;

    private sealed class Options
    {
        public string HostPath { get; set; } = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "samples", "Saraff.Twain.Aux.Sample.Host", "bin", "Debug", "net48",
            "Saraff.Twain.Aux.Sample.Host.exe"));

        public string Command { get; set; } = "info";

        public int Source { get; set; }

        public TransferMode Mode { get; set; } = TransferMode.Native;

        public NativeImageFormat Format { get; set; } = NativeImageFormat.Bmp;

        public string? Compression { get; set; }

        public bool ShowUI { get; set; } = true;

        public bool Impersonate { get; set; }

        public string? OutputPath { get; set; }

        public string? OutputDirectory { get; set; }
    }
}
