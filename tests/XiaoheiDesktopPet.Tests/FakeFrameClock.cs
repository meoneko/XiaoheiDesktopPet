using System;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeFrameClock : IFrameClock
{
    private Action? _onFrame;

    public double ElapsedSeconds { get; private set; }
    public bool FailOnStart { get; set; }
    public int DisposeCount { get; private set; }

    public void Start(Action onFrame)
    {
        if (FailOnStart)
        {
            throw new InvalidOperationException("Frame loop failed.");
        }

        _onFrame = onFrame;
    }

    public void Tick(double seconds)
    {
        ElapsedSeconds += seconds;
        _onFrame?.Invoke();
    }

    public void Dispose()
    {
        DisposeCount++;
        _onFrame = null;
    }
}
