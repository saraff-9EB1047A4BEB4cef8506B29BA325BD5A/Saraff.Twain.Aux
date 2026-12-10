using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Saraff.Twain.Aux.Threading;

/// <summary>
/// Single-threaded STA dispatcher with a WinForms message pump and nested pumping support.
/// Saraff.Twain 1.1.0 enforces that every TWAIN operation runs on the thread that performed
/// the first operation, so all host-side engine calls must go through this class.
/// </summary>
public sealed class StaDispatcher : IAsyncDisposable
{
    private readonly BlockingCollection<Func<Task>> _queue = new BlockingCollection<Func<Task>>();
    private readonly object _sync = new object();
    private Thread? _thread;
    private volatile bool _running;
    private int _disposed;
    private WindowsFormsSynchronizationContext? _syncContext;

    public bool IsCurrent => Thread.CurrentThread == this._thread;

    public void Start()
    {
        lock (this._sync)
        {
            if (this._thread is not null)
            {
                return;
            }

            this._thread = new Thread(this.Run)
            {
                IsBackground = true,
                Name = "Saraff.Twain.Aux STA"
            };
            this._thread.SetApartmentState(ApartmentState.STA);
            this._thread.Start();
        }
    }

    public Task<T> InvokeAsync<T>(Func<T> func)
    {
        if (func is null)
        {
            throw new ArgumentNullException(nameof(func));
        }

        if (this.IsCurrent)
        {
            return Task.FromResult(func());
        }

        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        this.Post(() =>
        {
            try
            {
                completion.TrySetResult(func());
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        });

        return completion.Task;
    }

    public Task InvokeAsync(Action action)
    {
        if (action is null)
        {
            throw new ArgumentNullException(nameof(action));
        }

        return this.InvokeAsync<object?>(() =>
        {
            action();
            return null;
        });
    }

    public void Post(Action action)
    {
        if (action is null)
        {
            throw new ArgumentNullException(nameof(action));
        }

        if (!this._running)
        {
            throw new InvalidOperationException("The STA dispatcher is not running.");
        }

        this._queue.Add(() =>
        {
            action();
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// Pumps queued work (including nested RPC requests) while waiting for <paramref name="task"/>.
    /// Must be called on the STA thread.
    /// </summary>
    public void RunNestedUntil(Task task)
    {
        if (task is null)
        {
            throw new ArgumentNullException(nameof(task));
        }

        if (!this.IsCurrent)
        {
            throw new InvalidOperationException("RunNestedUntil must be called on the STA thread.");
        }

        while (!task.IsCompleted)
        {
            Application.DoEvents();

            if (this._queue.TryTake(out var work, 10))
            {
                this.EnsureSynchronizationContext();
                work().GetAwaiter().GetResult();
            }
            else
            {
                Thread.Sleep(1);
            }
        }

        task.GetAwaiter().GetResult();
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref this._disposed, 1) != 0)
        {
            return;
        }

        this._running = false;
        this._queue.CompleteAdding();

        var thread = this._thread;
        if (thread is null || !thread.IsAlive || thread == Thread.CurrentThread)
        {
            return;
        }

        await Task.Run(() => thread.Join(TimeSpan.FromSeconds(5))).ConfigureAwait(false);
    }

    private void Run()
    {
        this._running = true;
        this.EnsureSynchronizationContext();

        while (this._running)
        {
            Application.DoEvents();

            if (this._queue.TryTake(out var work, 10))
            {
                try
                {
                    this.EnsureSynchronizationContext();
                    work().GetAwaiter().GetResult();
                }
                catch (Exception exception)
                {
                    Trace.TraceError("Saraff.Twain.Aux STA work item failed: " + exception);
                }
            }
            else
            {
                Thread.Sleep(1);
            }
        }
    }

    private void EnsureSynchronizationContext()
    {
        if (SynchronizationContext.Current is WindowsFormsSynchronizationContext)
        {
            return;
        }

        // Application.Run inside Twain32.Acquire installs and restores its own
        // context. The DirectX DS captures SynchronizationContext.Current in
        // OnEnableDS to marshal preview frames back to the TWAIN thread; after a
        // snapshot acquisition the previous restore can leave it null.
        this._syncContext ??= new WindowsFormsSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(this._syncContext);
    }
}
