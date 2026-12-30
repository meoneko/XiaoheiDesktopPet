using System.Threading;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Production <see cref="IDebounceScheduler"/> backed by a single reusable <see cref="Timer"/>.
/// </summary>
public sealed class TimerDebounceScheduler : IDebounceScheduler
{
    private readonly object _gate = new();
    private Timer? _timer;
    private Action? _pendingCallback;
    private bool _disposed;

    public void Schedule(TimeSpan delay, Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _pendingCallback = callback;
            TimeSpan safeDelay = delay < TimeSpan.Zero ? TimeSpan.Zero : delay;

            if (_timer == null)
            {
                _timer = new Timer(OnTimerElapsed, null, safeDelay, Timeout.InfiniteTimeSpan);
            }
            else
            {
                _timer.Change(safeDelay, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private void OnTimerElapsed(object? state)
    {
        Action? callbackToRun;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            callbackToRun = _pendingCallback;
            _pendingCallback = null;
        }

        callbackToRun?.Invoke();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _pendingCallback = null;
            _timer?.Dispose();
            _timer = null;
        }
    }
}
