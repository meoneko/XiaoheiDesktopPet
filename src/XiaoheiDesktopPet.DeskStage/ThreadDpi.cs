using System;

namespace XiaoheiDesktopPet.DeskStage;

// The pet process is system DPI aware; without this the Desk Stage is blurred on a screen with another scale.
internal readonly struct ThreadDpi : IDisposable
{
    private static readonly nint PerMonitorAwareV2 = -4;

    private readonly nint _previous;

    private ThreadDpi(nint previous) => _previous = previous;

    public static ThreadDpi PerMonitor() => new(NativeMethods.SetThreadDpiAwarenessContext(PerMonitorAwareV2));

    public void Dispose()
    {
        if (_previous != 0)
        {
            NativeMethods.SetThreadDpiAwarenessContext(_previous);
        }
    }
}
