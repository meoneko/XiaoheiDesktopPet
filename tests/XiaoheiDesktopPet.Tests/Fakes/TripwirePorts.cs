using System;
using System.Windows;
using XiaoheiDesktopPet.Input;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Runtime;

namespace XiaoheiDesktopPet.Tests;

// Every OS port in one: once armed, any call that reads or starts something fails the test.
// Releasing a port (Dispose, Stop, Hide, Close) reads nothing, so those stay allowed.
internal sealed class TripwirePorts : IKeyboardInput, IForegroundAppSource, IFocusSource, IDesktopStage
{
    public bool IsArmed { get; set; }
    public int Trips { get; private set; }

    public event Action<KeyStroke>? Stroked { add => Trip(); remove { } }

    event Action? IForegroundAppSource.Changed { add => Trip(); remove { } }

    event Action? IFocusSource.Moved { add => Trip(); remove { } }

    public event Action? OrderDisturbed { add { } remove { } }

    public nint Window => Read((nint)1);

    public bool IsVisible { get; private set; }

    // Only hides what the app itself draws.
    public bool ShowsCompanion { private get; set; }

    public Point CursorPosition => Read(default(Point));

    public ForegroundApp Describe(nint window) => Read(new ForegroundApp("notepad", IsClassicConsole: false));

    public WindowShape Shape(nint window) => Read(default(WindowShape));

    public StageCover CoverAbove(nint window) => ReadCover();

    public nint FocusedControl(nint window) => Read((nint)1);

    public void Check(nint window, bool styleOnly, Action<FieldAnswer> answer) => Trip();

    public StageCover ReadCover() => Read(new StageCover(Array.Empty<Rect>(), Array.Empty<WindowShape>()));

    public Point ToScreen(Point stagePoint) => Read(stagePoint);

    public void Start() => Trip();

    void IKeyboardInput.Stop()
    {
    }

    void IForegroundAppSource.Stop()
    {
    }

    void IFocusSource.Stop()
    {
    }

    public void Open(Action onReady)
    {
        Trip();
        IsVisible = true;
        onReady();
    }

    public void Show()
    {
        Trip();
        IsVisible = true;
    }

    public void Hide() => IsVisible = false;

    public void Close() => IsVisible = false;

    public void KeepOnTop() => Trip();

    public void HandlePolledInput(Point cursor) => Trip();

    public void Redraw() => Trip();

    public void Dispose()
    {
    }

    private T Read<T>(T value)
    {
        Trip();
        return value;
    }

    // Counted too, because a caller could swallow the exception.
    private void Trip()
    {
        if (IsArmed)
        {
            Trips++;
            throw new InvalidOperationException("A port was used while nothing may be read.");
        }
    }
}
