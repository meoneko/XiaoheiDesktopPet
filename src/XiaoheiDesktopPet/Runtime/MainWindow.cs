using System.Windows.Controls;
using System.Windows.Interop;
using Microsoft.Win32;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;

namespace XiaoheiDesktopPet.Runtime;

/// <summary>
/// Full-screen frameless, transparent, always-above-taskbar WPF desktop overlay window.
/// - Pets sit and walk right on top of the Windows Taskbar (Shell_TrayWnd) while empty pixels stay 100% click-through.
/// - The pastel bubble menu stays hidden until activated (right-click on any pet or via system tray) and auto-closes on outside click or Esc.
/// </summary>
public sealed class MainWindow : Window, IDesktopStage
{
    private readonly PetWorld _world;
    private readonly SettingsStore _settings;
    private readonly PetStageCanvas _stage;
    private readonly CompanionStackView _companionStack;
    private readonly CompanionNoteView _companionNote;
    private readonly BubbleMenuPanel _bubbleMenu;

    private bool _wasLeftMouseDownOutside;
    private Point _pointerDownPos;
    private bool _pointerMovedBeyondThreshold;
    private bool _isClosingForExit;
    private bool _letsClicksThrough;
    private bool _showsCompanion = true;
    private Action? _orderDisturbed;

    public MainWindow(PetWorld world, SettingsStore settings, Action openSettings, CompanionHub companion)
    {
        Title = "Xiaohei Desktop Pet";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = false;

        _world = world;
        _settings = settings;
        _stage = new PetStageCanvas(_world);
        _companionStack = new CompanionStackView(companion.Stack);
        _companionNote = new CompanionNoteView(companion.Cues);
        _bubbleMenu = new BubbleMenuPanel(_world, settings);
        _bubbleMenu.SettingsRequested += openSettings;
        settings.Changed += OnSettingsChanged;

        var root = new Grid { Background = null };
        root.Children.Add(_companionStack);
        root.Children.Add(_companionNote);
        root.Children.Add(_stage);
        root.Children.Add(_bubbleMenu);
        Content = root;

        _stage.MouseLeftButtonDown += OnStageMouseLeftButtonDown;
        _stage.MouseMove += OnStageMouseMove;
        _stage.MouseLeftButtonUp += OnStageMouseLeftButtonUp;
        _stage.MouseRightButtonUp += OnStageMouseRightButtonUp;
        _stage.LostMouseCapture += (_, _) => _world.CancelPointerInteraction();

        SourceInitialized += (_, _) => ApplyRenderMode();
        Loaded += OnWindowLoaded;
        Deactivated += (_, _) => _orderDisturbed?.Invoke();
        Closing += OnWindowClosing;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        SyncToPrimaryScreen();
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        Win32Interop.ConfigureDesktopOverlayWindow(this);
        SyncToPrimaryScreen();
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_isClosingForExit)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }

    public void OpenBubbleMenu()
    {
        _bubbleMenu.ShowNear(new Point(_world.MainCat.X, _world.MainCat.CenterY), ActualWidth, ActualHeight);
    }

    event Action? IDesktopStage.OrderDisturbed
    {
        add => _orderDisturbed += value;
        remove => _orderDisturbed -= value;
    }

    bool IDesktopStage.IsVisible => Visibility == Visibility.Visible;

    Point IDesktopStage.CursorPosition => Win32Interop.GetCursorPositionInDips(this);

    Point IDesktopStage.ToScreen(Point stagePoint) => PointToScreen(stagePoint);

    bool IDesktopStage.ShowsCompanion
    {
        set
        {
            _showsCompanion = value;
            _companionStack.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            _companionNote.Visibility = _companionStack.Visibility;
        }
    }

    void IDesktopStage.Open(Action onReady)
    {
        Loaded += (_, _) => onReady();
        Show();
    }

    void IDesktopStage.Show()
    {
        SyncToPrimaryScreen();
        // Or the badges of the moment it was hidden would show until the first frame.
        FollowCompanionStack();
        Show();
    }

    void IDesktopStage.Hide()
    {
        _bubbleMenu.HideMenu();
        Hide();
    }

    void IDesktopStage.Close()
    {
        _isClosingForExit = true;
        Close();
    }

    void IDesktopStage.KeepOnTop() => Win32Interop.EnsureAboveTaskbar(this);

    StageCover IDesktopStage.ReadCover()
        => Win32Screen.CoverAbove(new WindowInteropHelper(this).Handle, _settings.Current.SpanAllScreens);

    void IDesktopStage.Redraw()
    {
        _stage.InvalidateVisual();
        FollowCompanionStack();
    }

    private void FollowCompanionStack()
    {
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        _companionStack.Follow(_world, pixelsPerDip);
        _companionNote.Follow(_world, pixelsPerDip, _companionStack.ShownBounds);
    }

    // Windows gives a layered window the mouse wherever it drew something, so clicks pass a badge or a note only
    // while the whole window lets them through.
    private void LetClicksPassBadges(Point cursor)
    {
        bool isOnBadge = _showsCompanion && (_companionStack.Covers(cursor) || _companionNote.Covers(cursor))
            && (_world.ActivePet == null)
            && (_world.HitTestPet(cursor) == null)
            && !_bubbleMenu.IsPointInsideMenu(cursor);
        if (isOnBadge != _letsClicksThrough)
        {
            _letsClicksThrough = isOnBadge;
            Win32Interop.SetClickThrough(this, isOnBadge);
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(SyncToPrimaryScreen);
    }

    // Windows reports a taskbar that was moved or resized as a change of the desktop.
    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.Desktop)
        {
            Dispatcher.BeginInvoke(SyncToPrimaryScreen);
        }
    }

    private void OnSettingsChanged(PetSettings previous, PetSettings current)
    {
        ApplyRenderMode();

        if (current.WalkInsideTaskbar != previous.WalkInsideTaskbar)
        {
            string label = current.WalkInsideTaskbar ? "Ngồi trên thanh Taskbar!" : "Đứng mép trên Taskbar!";
            ApplyPlacement(label, Color.FromRgb(42, 112, 168));
        }

        if (current.SpanAllScreens != previous.SpanAllScreens)
        {
            string label = current.SpanAllScreens ? "Chạy trên tất cả màn hình!" : "Chỉ chạy màn hình chính!";
            ApplyPlacement(label, Color.FromRgb(56, 132, 198));
        }
    }

    // With the GPU, each frame of a transparent window is copied back to memory, which costs most across two
    // screens. In software a 2D pet that types costs more, so only Dual Stage, where it does not, draws that way.
    private void ApplyRenderMode()
    {
        if (HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.CompositionTarget is HwndTarget target)
        {
            target.RenderMode = _settings.Current.StageMode == StageMode.DualStage
                ? RenderMode.SoftwareOnly
                : RenderMode.Default;
        }
    }

    private void ApplyPlacement(string label, Color color)
    {
        SyncToPrimaryScreen();
        _world.SpawnFloatingText(_world.MainCat.X, _world.MainCat.HeadTopY - 22, label, color);
        _world.Sound.PlayPoke();
    }

    private void SyncToPrimaryScreen()
    {
        PetSettings settings = _settings.Current;
        // Reads the taskbar and the monitors, which waits in Anti-Cheat Safe Mode until the pet is shown again.
        if (settings.AntiCheatSafeMode)
        {
            return;
        }

        if (settings.SpanAllScreens)
        {
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth;
            Height = SystemParameters.VirtualScreenHeight;
        }
        else
        {
            Left = 0;
            Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;
        }

        var (bands, primaryFloorY) = Win32Interop.GetMonitorFloorBandsInWindowDips(
            this, settings.WalkInsideTaskbar, settings.SpanAllScreens);
        _world.UpdateStageBounds(Width, Height, primaryFloorY, bands);
        _companionStack.UseScreens(bands);
        _companionNote.UseScreens(bands);
    }

    void IDesktopStage.HandlePolledInput(Point cursor)
    {
        LetClicksPassBadges(cursor);

        // Allow cancelling slingshot aiming anytime via Esc
        if (_world.IsSlingshotAiming && Win32Interop.IsEscapePressed())
        {
            _stage.ReleaseMouseCapture();
            _world.CancelPointerInteraction();
        }

        // Auto-dismiss bubble menu when user presses Esc or clicks anywhere outside the menu (even on other apps)
        if (_bubbleMenu.IsMenuOpen)
        {
            if (Win32Interop.IsEscapePressed())
            {
                _bubbleMenu.HideMenu();
            }
            else
            {
                bool lmbDown = Win32Interop.IsLeftMouseDown();
                if (lmbDown && !_wasLeftMouseDownOutside && !_bubbleMenu.IsPointInsideMenu(cursor) && _world.HitTestPet(cursor) == null)
                {
                    _bubbleMenu.HideMenu();
                }
                _wasLeftMouseDownOutside = lmbDown;
            }
        }
        else
        {
            _wasLeftMouseDownOutside = false;
        }
    }

    private void OnStageMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        Point pos = e.GetPosition(_stage);
        PetEntity? hit = _world.HitTestPet(pos);
        if (hit == null)
        {
            _bubbleMenu.HideMenu();
            return;
        }

        if (e.ClickCount == 2)
        {
            _bubbleMenu.HideMenu();
            _world.RecallAll(pos);
            e.Handled = true;
            return;
        }

        _bubbleMenu.HideMenu();
        _pointerDownPos = pos;
        _pointerMovedBeyondThreshold = false;

        bool shiftHeld = Win32Interop.IsShiftPressed()
                         || (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;

        _world.BeginPointerInteraction(hit, pos, shiftHeld);
        _stage.CaptureMouse();
        e.Handled = true;
    }

    private void OnStageMouseMove(object sender, MouseEventArgs e)
    {
        if (_world.ActivePet == null)
            return;

        Point pos = e.GetPosition(_stage);
        if (!_pointerMovedBeyondThreshold)
        {
            double dist = (pos - _pointerDownPos).Length;
            if (dist > 6.0)
                _pointerMovedBeyondThreshold = true;
        }

        _world.UpdatePointerInteraction(pos, 1.0 / 60.0);
        e.Handled = true;
    }

    private void OnStageMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_world.ActivePet == null)
            return;

        // Before the release, whose own event cancels a drag that is still on.
        _world.EndPointerInteraction(wasClickWithoutDrag: !_pointerMovedBeyondThreshold);
        _stage.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void OnStageMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        // Right-clicking while aiming slingshot cancels the shot cleanly without opening the menu
        if (_world.IsSlingshotAiming)
        {
            _stage.ReleaseMouseCapture();
            _world.CancelPointerInteraction();
            e.Handled = true;
            return;
        }

        Point pos = e.GetPosition(_stage);
        PetEntity? hit = _world.HitTestPet(pos);
        if (hit == null)
        {
            _bubbleMenu.HideMenu();
            return;
        }

        if (_bubbleMenu.IsMenuOpen)
        {
            _bubbleMenu.HideMenu();
        }
        else
        {
            _bubbleMenu.ShowNear(new Point(hit.X, hit.CenterY), ActualWidth, ActualHeight);
        }

        e.Handled = true;
    }
}
