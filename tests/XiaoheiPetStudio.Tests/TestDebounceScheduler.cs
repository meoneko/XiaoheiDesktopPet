using System;
using System.Threading;
using XiaoheiDesktopPet.Services;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Deterministic manual debounce scheduler for headless hot-reload tests.
/// </summary>
internal sealed class TestDebounceScheduler : IDebounceScheduler
{
    private readonly ManualResetEventSlim _scheduled = new(false);
    private Action? _pending;

    public void Schedule(TimeSpan delay, Action callback)
    {
        _pending = callback;
        _scheduled.Set();
    }

    public bool WaitForSchedule(TimeSpan timeout)
    {
        return _scheduled.Wait(timeout);
    }

    public void Flush()
    {
        Action? action = _pending;
        _pending = null;
        _scheduled.Reset();
        action?.Invoke();
    }

    public void Dispose()
    {
        _pending = null;
        _scheduled.Dispose();
    }
}
