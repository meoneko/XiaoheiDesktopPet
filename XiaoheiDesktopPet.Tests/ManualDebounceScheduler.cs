using System;
using System.Threading;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Tests;

/// <summary>
/// Deterministic test double for <see cref="IDebounceScheduler"/> that lets tests
/// observe coalescing and flush pending hot-reload callbacks without timing flakiness.
/// </summary>
internal sealed class ManualDebounceScheduler : IDebounceScheduler
{
    private readonly object _gate = new();
    private readonly ManualResetEventSlim _scheduledSignal = new(false);
    private Action? _pendingCallback;
    private int _scheduleCallCount;

    public int ScheduleCallCount
    {
        get
        {
            lock (_gate)
            {
                return _scheduleCallCount;
            }
        }
    }

    public TimeSpan LastDelay { get; private set; }

    public void Schedule(TimeSpan delay, Action callback)
    {
        lock (_gate)
        {
            _scheduleCallCount++;
            LastDelay = delay;
            _pendingCallback = callback;
            _scheduledSignal.Set();
        }
    }

    public bool WaitForSchedule(TimeSpan timeout)
    {
        return _scheduledSignal.Wait(timeout);
    }

    public void Flush()
    {
        Action? callback;
        lock (_gate)
        {
            callback = _pendingCallback;
            _pendingCallback = null;
            _scheduledSignal.Reset();
        }

        callback?.Invoke();
    }

    public void Dispose()
    {
        _scheduledSignal.Dispose();
    }
}
