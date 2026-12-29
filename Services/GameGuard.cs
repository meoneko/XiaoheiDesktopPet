using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.UI;

namespace XiaoheiDesktopPet.Services;

public sealed class GameGuard
{
    private const double LookIntervalSeconds = 0.15;
    private const double ReleaseDelaySeconds = 1.5;
    private const double GuardedFrameSeconds = 1.0 / 30;
    // A frame due this soon is drawn now, so timer jitter does not cost a whole display refresh.
    private const double FrameSlackSeconds = 0.004;

    private static readonly HashSet<string> ShellClasses = new(StringComparer.Ordinal)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        // Start, Search, the notification center and the lock screen.
        "Windows.UI.Core.CoreWindow",
        // Task switcher and task view.
        "XamlExplorerHostIslandWindow",
        "MultitaskingViewFrame",
        "TaskSwitcherWnd",
        "ForegroundStaging"
    };

    private readonly IForegroundAppSource _foreground;
    private readonly Func<bool> _isEnabled;
    private readonly Func<IDeskStage?> _deskStage;
    private readonly Func<ICompanionOverlay?>? _overlay;
    private IDesktopStage? _stage;
    private StageCover? _cover;
    private bool _isRunning;
    private double _lastLookSeconds;
    private double _lastFullscreenSeconds;
    private double _nextFrameSeconds;

    public bool IsOn { get; private set; }
    public bool IsStageCovered { get; private set; }
    public bool IsDeskCovered { get; private set; }

    public GameGuard(
        IForegroundAppSource foreground,
        Func<bool> isEnabled,
        Func<IDeskStage?> deskStage,
        Func<ICompanionOverlay?>? overlay = null)
    {
        _overlay = overlay;
        _deskStage = deskStage;
        _foreground = foreground;
        _isEnabled = isEnabled;
    }

    public void Start(IDesktopStage? stage, double now)
    {
        _stage = stage;
        _isRunning = true;
        Refresh(now);
    }

    public void Stop()
    {
        _isRunning = false;
        IsOn = false;
        IsStageCovered = false;
        IsDeskCovered = false;
        _cover = null;
    }

    // Looks again on a timer too: going fullscreen in place (F11, a video) raises no foreground event.
    public void Tick(double now)
    {
        if (now - _lastLookSeconds > LookIntervalSeconds)
        {
            Refresh(now);
        }
    }

    public void Refresh(double now)
    {
        if (!_isRunning)
        {
            return;
        }

        _lastLookSeconds = now;
        UpdateIsOn(now);
        IsStageCovered = false;
        IsDeskCovered = IsOn && (_deskStage() is { } desk) && IsHidden(desk.Handle);
        _cover = null;
        IDesktopStage? shown = _stage is { IsVisible: true } ? _stage : null;
        if (!IsOn)
        {
            shown?.KeepOnTop();
            // Each goes right beneath the one before it: the 2D pet, the badges of the Desk Stage, its window.
            _overlay?.Invoke()?.KeepOnTop();
            _deskStage()?.KeepOnTop();
        }
        else if (shown != null)
        {
            _cover = shown.ReadCover();
            IsStageCovered = IsCovered(_cover);
        }
    }

    private bool IsHidden(nint window)
    {
        if (window == 0)
        {
            return false;
        }

        Rect bounds = _foreground.Shape(window).Bounds;
        return (bounds.Width > 0) && IsCovered(bounds, _foreground.CoverAbove(window).WindowsAbove);
    }

    // One screen of several can be covered while the stage as a whole is not.
    public bool IsCoveredAt(Point screenPoint)
    {
        return (_cover != null) && _cover.Monitors.Any(
            monitor => monitor.Contains(screenPoint) && IsCovered(monitor, _cover.WindowsAbove));
    }

    // Paced by a running schedule, so a 75 or 144 Hz display still averages 30.
    public bool IsFrameDue(double now)
    {
        if (!IsOn)
        {
            return true;
        }

        if (now < (_nextFrameSeconds - FrameSlackSeconds))
        {
            return false;
        }

        _nextFrameSeconds += GuardedFrameSeconds;
        if (_nextFrameSeconds <= now)
        {
            _nextFrameSeconds = now + GuardedFrameSeconds;
        }

        return true;
    }

    // On at once, so nothing is raised over a game; off only after a while, so a short switch away changes nothing.
    private void UpdateIsOn(double now)
    {
        if (!_isEnabled())
        {
            IsOn = false;
        }
        else if (IsFullscreen(_foreground.Shape(_foreground.Window)))
        {
            IsOn = true;
            _lastFullscreenSeconds = now;
        }
        else if (now - _lastFullscreenSeconds >= ReleaseDelaySeconds)
        {
            IsOn = false;
        }
    }

    // A maximized window covers the screen too when the taskbar hides itself; its frame tells it apart.
    private static bool IsFullscreen(WindowShape window)
        => IsApplication(window) && !(window.IsMaximized && window.HasFrame) && Covers(window, window.Monitor);

    private static bool IsApplication(WindowShape window)
        => !window.IsOwnProcess && !ShellClasses.Contains(window.ClassName ?? string.Empty);

    private static bool Covers(WindowShape window, Rect monitor) => (monitor.Width > 0) && window.Bounds.Contains(monitor);

    private static bool IsCovered(StageCover cover)
        => (cover.Monitors.Count > 0) && cover.Monitors.All(monitor => IsCovered(monitor, cover.WindowsAbove));

    private static bool IsCovered(Rect monitor, IReadOnlyList<WindowShape> windowsAbove)
        => windowsAbove.Any(window => IsApplication(window) && !window.IsSeeThrough && Covers(window, monitor));
}
