using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Transfers;

namespace Saraff.Twain.Aux.Client;

internal sealed class AutomaticTransferCoordinator : IClientTransferCoordinator, IAsyncDisposable
{
    private readonly TwainAuxClientOptions _options;
    private readonly ITwainHost _host;
    private readonly string _transferDirectory;
    private readonly string? _hostSid;
    private readonly string? _clientSid;
    private TransferMode _mode;
    private NativeImageFormat _format;
    private TransferOptions? _transfer;
    private NativePipeServer? _nativeServer;
    private Task<TransferResult>? _nativeRead;
    private MemoryTransferAssembler? _assembler;
    private bool _nativeFallback;
    private bool _disposed;

    public AutomaticTransferCoordinator(
        TwainAuxClientOptions options,
        ITwainHost host,
        string transferDirectory,
        string? hostSid,
        string? clientSid)
    {
        this._options = options;
        this._host = host;
        this._transferDirectory = transferDirectory;
        this._hostSid = hostSid;
        this._clientSid = clientSid;
    }

    public event EventHandler<TransferResult>? TransferCompleted;

    public TransferResult? LastTransfer { get; private set; }

    public void BeginAcquire(AcquireRequest request)
    {
        this._mode = request.Mode;
        this._format = request.Transfer?.NativeFormat ?? this._options.NativeFormat;
        this._transfer = request.Transfer;
        this._assembler = null;
        this._nativeFallback = false;
        this.LastTransfer = null;

        request.Transfer ??= new TransferOptions();
        request.Transfer.TransferDirectory ??= this._transferDirectory;
        request.Transfer.ClientUserSid ??= this._clientSid;
        request.Transfer.NativeFormat = this._format;
    }

    public Task OnXferDoneAsync(XferDoneEventArgs args)
    {
        if (this._mode == TransferMode.Native)
        {
            if (args.NativeSink is not null)
            {
                // The application provided its own sink; the coordinator cannot read it.
                return Task.CompletedTask;
            }

            try
            {
                var pipeName = "saraff.twain.aux." + Guid.NewGuid().ToString("N") + "." + args.Dto.ImageIndex;
                var maxBytes = this._options.MaxNativeImageBytes;
                var timeout = this._transfer?.PipeConnectTimeoutMs ?? this._options.PipeConnectTimeoutMs;
                this._nativeServer = NativePipeServer.Create(pipeName, this._hostSid, this._format, maxBytes, timeout);
                this._nativeRead = this._nativeServer.StartRead();
                args.NativeSink = this._nativeServer.Sink;
            }
            catch (Exception exception)
            {
                this._nativeFallback = true;
                args.NativeSink = null;
                this.SetResult(new TransferResult
                {
                    Mode = TransferMode.Native,
                    Format = this._format,
                    Error = "Native pipe setup failed: " + exception.Message
                });
            }

            return Task.CompletedTask;
        }

        if (this._mode == TransferMode.MemoryTiff)
        {
            if (this._nativeServer is null)
            {
                this.SetResult(new TransferResult
                {
                    Mode = TransferMode.MemoryTiff,
                    Format = NativeImageFormat.Tiff,
                    Error = "MemXfer TIFF pipe was not created during SetupMemXfer."
                });
                return Task.CompletedTask;
            }

            this._nativeRead = this._nativeServer.StartRead();
            return Task.CompletedTask;
        }

        if (this._mode == TransferMode.MemoryMultipageTiff)
        {
            // The host accumulates all pages and writes one TIFF at AcquireCompleted.
            return Task.CompletedTask;
        }

        if (this._mode == TransferMode.Memory || this._mode == TransferMode.MemFile)
        {
            var assembler = this._assembler;
            if (assembler is not null)
            {
                var result = assembler.Build();
                result.Mode = this._mode;
                result.Format = this._format;
                if (result.ImageInfo is null)
                {
                    result.ImageInfo = args.Dto.ImageInfo;
                }

                if (this._mode == TransferMode.MemFile && result.Data is { Length: > 0 })
                {
                    Directory.CreateDirectory(this._transferDirectory);
                    var path = Path.Combine(
                        this._transferDirectory,
                        "memfile-" + args.Dto.ImageIndex + "-" + Guid.NewGuid().ToString("N") + ".bin");
                    File.WriteAllBytes(path, result.Data);
                    result.FilePath = path;
                }

                this.SetResult(result);
            }
        }

        return Task.CompletedTask;
    }

    public async Task OnEndXferAsync(EndXferEventArgs args)
    {
        if (this._mode != TransferMode.Native)
        {
            return;
        }

        if (this._nativeRead is not null)
        {
            try
            {
                var result = await this._nativeRead.ConfigureAwait(false);
                result.Mode = TransferMode.Native;
                result.Format = this._format;
                this.SetResult(result);
            }
            catch (Exception exception)
            {
                if (this._nativeFallback)
                {
                    await this.TryFetchMemoryFallbackAsync(args.Dto.ImageIndex).ConfigureAwait(false);
                }
                else
                {
                    this.SetResult(new TransferResult
                    {
                        Mode = TransferMode.Native,
                        Format = this._format,
                        Error = "Native pipe read failed: " + exception.Message
                    });
                }
            }
            finally
            {
                this._nativeRead = null;
                if (this._nativeServer is not null)
                {
                    await this._nativeServer.DisposeAsync().ConfigureAwait(false);
                    this._nativeServer = null;
                }
            }

            return;
        }

        if (this._nativeFallback)
        {
            await this.TryFetchMemoryFallbackAsync(args.Dto.ImageIndex).ConfigureAwait(false);
        }
    }

    public Task OnSetupMemXferAsync(SetupMemXferEventArgs args)
    {
        if (this._mode == TransferMode.MemoryMultipageTiff)
        {
            if (this._nativeServer is null)
            {
                try
                {
                    var pipeName = "saraff.twain.aux.multitiff." + Guid.NewGuid().ToString("N");
                    var maxBytes = this._transfer?.MaxTiffBytes ?? this._options.MaxNativeImageBytes;
                    var timeout = this._transfer?.PipeConnectTimeoutMs ?? this._options.PipeConnectTimeoutMs;
                    this._nativeServer = NativePipeServer.Create(
                        pipeName,
                        this._hostSid,
                        NativeImageFormat.Tiff,
                        maxBytes,
                        timeout,
                        startRead: false);
                }
                catch (Exception exception)
                {
                    args.Cancel = true;
                    this.SetResult(new TransferResult
                    {
                        Mode = TransferMode.MemoryMultipageTiff,
                        Format = NativeImageFormat.Tiff,
                        Error = "MemXfer multi-page TIFF pipe setup failed: " + exception.Message
                    });
                    return Task.CompletedTask;
                }
            }

            args.NativeSink = this._nativeServer.Sink;
            return Task.CompletedTask;
        }

        if (this._mode == TransferMode.MemoryTiff)
        {
            try
            {
                var pipeName = "saraff.twain.aux.memtiff." + Guid.NewGuid().ToString("N") + "." + args.Dto.ImageIndex;
                var maxBytes = this._transfer?.MaxTiffBytes ?? this._options.MaxNativeImageBytes;
                var timeout = this._transfer?.PipeConnectTimeoutMs ?? this._options.PipeConnectTimeoutMs;
                this._nativeServer = NativePipeServer.Create(
                    pipeName,
                    this._hostSid,
                    NativeImageFormat.Tiff,
                    maxBytes,
                    timeout,
                    startRead: false);
                args.NativeSink = this._nativeServer.Sink;
            }
            catch (Exception exception)
            {
                args.Cancel = true;
                this.SetResult(new TransferResult
                {
                    Mode = TransferMode.MemoryTiff,
                    Format = NativeImageFormat.Tiff,
                    Error = "MemXfer TIFF pipe setup failed: " + exception.Message
                });
            }

            return Task.CompletedTask;
        }

        if (this._mode == TransferMode.Memory || this._mode == TransferMode.MemFile)
        {
            var info = args.Dto.ImageInfo ?? new ImageInfoDto();
            var limit = this._transfer?.MaxMemoryBytes ?? this._options.MaxMemoryImageBytes;
            this._assembler = new MemoryTransferAssembler(info, this._mode == TransferMode.MemFile, limit, args.Dto.Palette);
        }

        return Task.CompletedTask;
    }

    public Task OnMemXferAsync(MemXferEventArgs args)
    {
        if ((this._mode == TransferMode.Memory || this._mode == TransferMode.MemFile) && this._assembler is not null)
        {
            if (!this._assembler.Add(args.Dto))
            {
                args.Cancel = true;
                this.SetResult(new TransferResult
                {
                    Mode = this._mode,
                    Format = this._format,
                    Error = "Memory transfer exceeds the configured size limit."
                });
            }
        }

        return Task.CompletedTask;
    }

    public Task OnMemMultipageTiffReadyAsync(MemTiffReadyDto dto)
    {
        if (this._mode != TransferMode.MemoryMultipageTiff)
        {
            return Task.CompletedTask;
        }

        if (this._nativeServer is null)
        {
            this.SetResult(new TransferResult
            {
                Mode = TransferMode.MemoryMultipageTiff,
                Format = NativeImageFormat.Tiff,
                Error = "MemXfer multi-page TIFF pipe was not created."
            });
            return Task.CompletedTask;
        }

        this._nativeRead = this._nativeServer.StartRead();
        return Task.CompletedTask;
    }

    public async Task OnMemTiffCompletedAsync(MemTiffCompletedDto dto)
    {
        if (this._mode != TransferMode.MemoryTiff && this._mode != TransferMode.MemoryMultipageTiff)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(dto.Error))
        {
            this.SetResult(new TransferResult
            {
                Mode = this._mode,
                Format = NativeImageFormat.Tiff,
                PageCount = Math.Max(1, dto.PageCount),
                Error = dto.Error
            });
            await this.DisposeNativeServerAsync().ConfigureAwait(false);
            return;
        }

        var read = this._nativeRead;
        if (read is null)
        {
            this.SetResult(new TransferResult
            {
                Mode = this._mode,
                Format = NativeImageFormat.Tiff,
                PageCount = Math.Max(1, dto.PageCount),
                Error = "MemXfer TIFF read was not started."
            });
            await this.DisposeNativeServerAsync().ConfigureAwait(false);
            return;
        }

        try
        {
            var result = await read.ConfigureAwait(false);
            result.Mode = this._mode;
            result.Format = NativeImageFormat.Tiff;
            result.PageCount = Math.Max(1, dto.PageCount);
            result.TiffCompression = dto.TiffCompression;
            this.SetResult(result);
        }
        catch (Exception exception)
        {
            this.SetResult(new TransferResult
            {
                Mode = this._mode,
                Format = NativeImageFormat.Tiff,
                PageCount = Math.Max(1, dto.PageCount),
                Error = "MemXfer TIFF read failed: " + exception.Message
            });
        }
        finally
        {
            this._nativeRead = null;
            await this.DisposeNativeServerAsync().ConfigureAwait(false);
        }
    }

    public async Task OnAcquireCompletedAsync(AcquireCompletedDto dto)
    {
        if ((this._mode == TransferMode.MemoryTiff || this._mode == TransferMode.MemoryMultipageTiff) &&
            this._nativeServer is not null)
        {
            if (this.LastTransfer is null)
            {
                this.SetResult(new TransferResult
                {
                    Mode = this._mode,
                    Format = NativeImageFormat.Tiff,
                    Error = "MemXfer TIFF was not completed before AcquireCompleted."
                });
            }

            this._nativeRead = null;
            await this.DisposeNativeServerAsync().ConfigureAwait(false);
        }
    }

    private async Task DisposeNativeServerAsync()
    {
        if (this._nativeServer is not null)
        {
            await this._nativeServer.DisposeAsync().ConfigureAwait(false);
            this._nativeServer = null;
        }
    }

    public Task OnSetupFileXferAsync(SetupFileXferEventArgs args)
    {
        if (this._mode == TransferMode.File && string.IsNullOrWhiteSpace(args.FileName))
        {
            Directory.CreateDirectory(this._transferDirectory);
            args.FileName = Path.Combine(
                this._transferDirectory,
                "scan-" + args.Dto.ImageIndex + "-" + Guid.NewGuid().ToString("N") + ".img");
        }

        return Task.CompletedTask;
    }

    public async Task OnFileXferAsync(FileXferEventArgs args)
    {
        if (this._mode != TransferMode.File)
        {
            return;
        }

        try
        {
            var path = args.Dto.FileName;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                this.SetResult(new TransferResult
                {
                    Mode = TransferMode.File,
                    Format = this._format,
                    FilePath = path,
                    Error = "Transferred file is missing."
                });
                return;
            }

            var data = await Task.Run(() => File.ReadAllBytes(path)).ConfigureAwait(false);
            var result = new TransferResult
            {
                Mode = TransferMode.File,
                Format = this._format,
                FilePath = path,
                Data = data,
                Image = ImageDataMaterializer.TryCreateImage(data)
            };
            this.SetResult(result);

            if (this._options.DeleteTransferredFiles && this.IsInsideTransferDirectory(path))
            {
                try
                {
                    File.Delete(path);
                }
                catch
                {
                }
            }
        }
        catch (Exception exception)
        {
            this.SetResult(new TransferResult
            {
                Mode = TransferMode.File,
                Format = this._format,
                Error = "File transfer failed: " + exception.Message
            });
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (this._disposed)
        {
            return;
        }

        this._disposed = true;
        if (this._nativeServer is not null)
        {
            await this._nativeServer.DisposeAsync().ConfigureAwait(false);
            this._nativeServer = null;
        }
    }

    private async Task TryFetchMemoryFallbackAsync(int imageIndex)
    {
        try
        {
            var bytes = await this._host.GetImageBytesAsync(
                new ImageIndexRequest { Index = imageIndex },
                CancellationToken.None).ConfigureAwait(false);

            this.SetResult(new TransferResult
            {
                Mode = TransferMode.Native,
                Format = this._format,
                Data = bytes,
                Image = ImageDataMaterializer.TryCreateImage(bytes)
            });
        }
        catch (Exception exception)
        {
            this.SetResult(new TransferResult
            {
                Mode = TransferMode.Native,
                Format = this._format,
                Error = "Native fallback failed: " + exception.Message
            });
        }
    }

    private bool IsInsideTransferDirectory(string path)
    {
        try
        {
            var fullPath = Path.GetFullPath(path);
            var root = Path.GetFullPath(this._transferDirectory)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private void SetResult(TransferResult result)
    {
        this.LastTransfer = result;
        this.TransferCompleted?.Invoke(this, result);
    }
}
