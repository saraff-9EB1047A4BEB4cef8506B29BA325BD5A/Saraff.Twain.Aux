using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Saraff.Twain.Aux.Transport;

public sealed class ProcessTransport : IAuxTransport
{
    private readonly Process _process;
    private readonly TaskCompletionSource<int> _exit =
        new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly StringBuilder _errorLog = new StringBuilder();
    private readonly object _errorSync = new object();
    private readonly Task _errorReader;

    private ProcessTransport(Process process)
    {
        this._process = process;
        this.Input = process.StandardOutput.BaseStream;
        this.Output = process.StandardInput.BaseStream;
        this._errorReader = Task.Run(this.ReadErrorAsync);

        process.EnableRaisingEvents = true;
        process.Exited += (_, __) => this._exit.TrySetResult(process.ExitCode);
        if (process.HasExited)
        {
            this._exit.TrySetResult(process.ExitCode);
        }
    }

    public Stream Input { get; }

    public Stream Output { get; }

    public string ErrorLog
    {
        get
        {
            lock (this._errorSync)
            {
                return this._errorLog.ToString();
            }
        }
    }

    public static ProcessTransport Start(string fileName, string? workingDirectory = null, string? arguments = null)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentException("Host executable path is required.", nameof(fileName));
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments ?? string.Empty,
            WorkingDirectory = workingDirectory ?? Directory.GetCurrentDirectory(),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        var process = Process.Start(startInfo);
        if (process is null)
        {
            throw new InvalidOperationException("Failed to start the host process.");
        }

        return new ProcessTransport(process);
    }

    public async Task<int> WaitForExitAsync(CancellationToken cancellationToken)
    {
        using (cancellationToken.Register(() => this._exit.TrySetCanceled(cancellationToken)))
        {
            return await this._exit.Task.ConfigureAwait(false);
        }
    }

    public void Kill()
    {
        try
        {
            if (!this._process.HasExited)
            {
#if NET8_0_OR_GREATER
                this._process.Kill(entireProcessTree: true);
#else
                this._process.Kill();
#endif
            }
        }
        catch
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            this._process.StandardInput.Close();
        }
        catch
        {
        }

        this.Kill();

        try
        {
            await Task.WhenAny(this._errorReader, Task.Delay(250)).ConfigureAwait(false);
        }
        catch
        {
        }

        try
        {
            this._process.StandardOutput.Dispose();
            this._process.StandardError.Dispose();
        }
        catch
        {
        }

        this._process.Dispose();
    }

    private async Task ReadErrorAsync()
    {
        try
        {
            var reader = this._process.StandardError;
            while (true)
            {
                var line = await reader.ReadLineAsync().ConfigureAwait(false);
                if (line is null)
                {
                    break;
                }

                lock (this._errorSync)
                {
                    if (this._errorLog.Length > 64 * 1024)
                    {
                        this._errorLog.Clear();
                    }

                    this._errorLog.AppendLine(line);
                }
            }
        }
        catch
        {
        }
    }
}
