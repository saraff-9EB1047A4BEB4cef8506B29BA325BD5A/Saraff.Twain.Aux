using System;
using System.Threading.Tasks;
using Saraff.Twain.Aux.Contracts;

namespace Saraff.Twain.Aux.Client;

public sealed class XferDoneEventArgs : EventArgs
{
    public XferDoneEventArgs(XferDoneDto dto)
    {
        this.Dto = dto;
    }

    public XferDoneDto Dto { get; }

    public bool Cancel { get; set; }

    public NativeSinkDto? NativeSink { get; set; }
}

public sealed class EndXferEventArgs : EventArgs
{
    public EndXferEventArgs(EndXferDto dto)
    {
        this.Dto = dto;
    }

    public EndXferDto Dto { get; }

    public bool Cancel { get; set; }
}

public sealed class SetupMemXferEventArgs : EventArgs
{
    public SetupMemXferEventArgs(SetupMemXferDto dto)
    {
        this.Dto = dto;
    }

    public SetupMemXferDto Dto { get; }

    public bool Cancel { get; set; }

    public uint? BufferSize { get; set; }

    public NativeSinkDto? NativeSink { get; set; }
}

public sealed class MemXferEventArgs : EventArgs
{
    public MemXferEventArgs(MemChunkDto dto)
    {
        this.Dto = dto;
    }

    public MemChunkDto Dto { get; }

    public bool Cancel { get; set; }
}

public sealed class SetupFileXferEventArgs : EventArgs
{
    public SetupFileXferEventArgs(SetupFileXferDto dto)
    {
        this.Dto = dto;
    }

    public SetupFileXferDto Dto { get; }

    public bool Cancel { get; set; }

    public string? FileName { get; set; }
}

public sealed class FileXferEventArgs : EventArgs
{
    public FileXferEventArgs(FileXferDto dto)
    {
        this.Dto = dto;
    }

    public FileXferDto Dto { get; }

    public bool Cancel { get; set; }
}

public sealed class TwainClientCallbacks : ITwainClientCallbacks
{
    internal IClientTransferCoordinator? Coordinator { get; set; }

    public event EventHandler<XferDoneEventArgs>? XferDone;

    public event EventHandler<EndXferEventArgs>? EndXfer;

    public event EventHandler<SetupMemXferEventArgs>? SetupMemXfer;

    public event EventHandler<MemXferEventArgs>? MemXfer;

    public event EventHandler<MemTiffCompletedDto>? MemTiffCompleted;

    public event EventHandler<SetupFileXferEventArgs>? SetupFileXfer;

    public event EventHandler<FileXferEventArgs>? FileXfer;

    public event EventHandler<TwainStateDto>? TwainStateChanged;

    public event EventHandler<AcquireCompletedDto>? AcquireCompleted;

    public event EventHandler<AcquireErrorDto>? AcquireError;

    public event EventHandler<DeviceEventDto>? DeviceEvent;

    public event EventHandler<LogDto>? Log;

    public async Task<XferDoneReply> OnXferDoneAsync(XferDoneDto dto)
    {
        var args = new XferDoneEventArgs(dto);
        if (this.Coordinator is not null)
        {
            await this.Coordinator.OnXferDoneAsync(args).ConfigureAwait(false);
        }

        this.XferDone?.Invoke(this, args);
        return new XferDoneReply
        {
            Cancel = args.Cancel,
            NativeSink = args.NativeSink
        };
    }

    public async Task<EventReply> OnEndXferAsync(EndXferDto dto)
    {
        var args = new EndXferEventArgs(dto);
        if (this.Coordinator is not null)
        {
            await this.Coordinator.OnEndXferAsync(args).ConfigureAwait(false);
        }

        this.EndXfer?.Invoke(this, args);
        return new EventReply { Cancel = args.Cancel };
    }

    public async Task<SetupMemXferReply> OnSetupMemXferAsync(SetupMemXferDto dto)
    {
        var args = new SetupMemXferEventArgs(dto);
        if (this.Coordinator is not null)
        {
            await this.Coordinator.OnSetupMemXferAsync(args).ConfigureAwait(false);
        }

        this.SetupMemXfer?.Invoke(this, args);
        return new SetupMemXferReply
        {
            Cancel = args.Cancel,
            BufferSize = args.BufferSize,
            NativeSink = args.NativeSink
        };
    }

    public async Task<EventReply> OnMemXferAsync(MemChunkDto dto)
    {
        var args = new MemXferEventArgs(dto);
        if (this.Coordinator is not null)
        {
            await this.Coordinator.OnMemXferAsync(args).ConfigureAwait(false);
        }

        this.MemXfer?.Invoke(this, args);
        return new EventReply { Cancel = args.Cancel };
    }

    public async Task OnMemTiffCompletedAsync(MemTiffCompletedDto dto)
    {
        if (this.Coordinator is not null)
        {
            await this.Coordinator.OnMemTiffCompletedAsync(dto).ConfigureAwait(false);
        }

        this.MemTiffCompleted?.Invoke(this, dto);
    }

    public async Task OnMemMultipageTiffReadyAsync(MemTiffReadyDto dto)
    {
        if (this.Coordinator is not null)
        {
            await this.Coordinator.OnMemMultipageTiffReadyAsync(dto).ConfigureAwait(false);
        }
    }

    public async Task<SetupFileXferReply> OnSetupFileXferAsync(SetupFileXferDto dto)
    {
        var args = new SetupFileXferEventArgs(dto);
        if (this.Coordinator is not null)
        {
            await this.Coordinator.OnSetupFileXferAsync(args).ConfigureAwait(false);
        }

        this.SetupFileXfer?.Invoke(this, args);
        return new SetupFileXferReply
        {
            Cancel = args.Cancel,
            FileName = args.FileName
        };
    }

    public async Task<EventReply> OnFileXferAsync(FileXferDto dto)
    {
        var args = new FileXferEventArgs(dto);
        if (this.Coordinator is not null)
        {
            await this.Coordinator.OnFileXferAsync(args).ConfigureAwait(false);
        }

        this.FileXfer?.Invoke(this, args);
        return new EventReply { Cancel = args.Cancel };
    }

    public Task OnTwainStateChangedAsync(TwainStateDto dto)
    {
        this.TwainStateChanged?.Invoke(this, dto);
        return Task.CompletedTask;
    }

    public Task OnAcquireCompletedAsync(AcquireCompletedDto dto)
    {
        this.AcquireCompleted?.Invoke(this, dto);
        return Task.CompletedTask;
    }

    public Task OnAcquireErrorAsync(AcquireErrorDto dto)
    {
        this.AcquireError?.Invoke(this, dto);
        return Task.CompletedTask;
    }

    public Task OnDeviceEventAsync(DeviceEventDto dto)
    {
        this.DeviceEvent?.Invoke(this, dto);
        return Task.CompletedTask;
    }

    public Task OnLogAsync(LogDto dto)
    {
        this.Log?.Invoke(this, dto);
        return Task.CompletedTask;
    }
}
