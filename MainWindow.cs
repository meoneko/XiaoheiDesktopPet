using System.Diagnostics;
using System.IO;
using System.Windows.Controls;
using Microsoft.Win32;
using XiaoheiDesktopPet.Controls;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using XiaoheiDesktopPet.UI;

namespace XiaoheiDesktopPet;

/// <summary>
/// Full-screen frameless, transparent, always-above-taskbar WPF desktop overlay window.
/// - Pets sit and walk right on top of the Windows Taskbar (Shell_TrayWnd) while empty pixels stay 100% click-through.
/// - The pastel bubble menu stays hidden until activated (right-click on any pet or via system tray) and auto-closes on outside click or Esc.
/// </summary>
public sealed class MainWindow : Window
{
    private readonly PetWorld _world;
    private readonly PetStageCanvas _stage;
    private readonly BubbleMenuPanel _bubbleMenu;
    private readonly GlobalKeyboardHook _keyboardHook;
    private readonly TrayIconService _trayIcon;
    private readonly PetStudioLauncher _studioLauncher = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private double _lastFrameSeconds;
    private double _lastTopmostSyncSeconds;
    private bool _walkInsideTaskbar = true; // True = true Taskbar Pet sitting directly ON the taskbar!
    private bool _spanAllScreens = true;    // True = span across all connected monitors!
    private bool _wasLeftMouseDownOutside;
    private Point _pointerDownPos;
    private bool _pointerMovedBeyondThreshold;
    private bool _isExiting;

    public MainWindow()
    {
        Title = "Xiaohei Desktop Pet";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = false;

        _world = new PetWorld();
        _stage = new PetStageCanvas(_world);
        _bubbleMenu = new BubbleMenuPanel(
            _world,
            () => _walkInsideTaskbar,
            SetWalkInsideTaskbar);

        var root = new Grid { Background = null };
        root.Children.Add(_stage);
        root.Children.Add(_bubbleMenu);
        Content = root;

        _stage.MouseLeftButtonDown += OnStageMouseLeftButtonDown;
        _stage.MouseMove += OnStageMouseMove;
        _stage.MouseLeftButtonUp += OnStageMouseLeftButtonUp;
        _stage.MouseRightButtonUp += OnStageMouseRightButtonUp;

        _keyboardHook = new GlobalKeyboardHook();
        _keyboardHook.KeyPressed += keyLabel =>
        {
            Dispatcher.BeginInvoke(() => _world.OnGlobalKeyPressed(keyLabel));
        };

        _trayIcon = new TrayIconService(
            _world,
            _keyboardHook,
            () => _bubbleMenu.ShowNear(new Point(_world.MainCat.X, _world.MainCat.CenterY), ActualWidth, ActualHeight),
            () => _bubbleMenu.MenuStyle,
            style => _bubbleMenu.SetMenuStyle(style),
            () => _spanAllScreens,
            SetSpanAllScreens,
            SetWalkInsideTaskbar,
            TogglePetVisibility,
            ExitApplication,
            LaunchPetStudio);

        Loaded += OnWindowLoaded;
        Deactivated += (_, _) => Win32Interop.EnsureAboveTaskbar(this);
        Closing += OnWindowClosing;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

        SyncToPrimaryScreen();
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        Win32Interop.ConfigureDesktopOverlayWindow(this);
        SyncToPrimaryScreen();

        _keyboardHook.Start();
        SpritePackLoader.Manager.AvailablePacksChanged += OnAvailablePacksChanged;
        SpritePackLoader.Manager.ActivePackReloaded += OnActivePackReloaded;
        SpritePackLoader.StartWatching();
        _lastFrameSeconds = _clock.Elapsed.TotalSeconds;
        _lastTopmostSyncSeconds = _lastFrameSeconds;
        CompositionTarget.Rendering += OnCompositionRendering;
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_isExiting)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        CompositionTarget.Rendering -= OnCompositionRendering;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        SpritePackLoader.Manager.AvailablePacksChanged -= OnAvailablePacksChanged;
        SpritePackLoader.Manager.ActivePackReloaded -= OnActivePackReloaded;
        SpritePackLoader.StopWatching();
        _keyboardHook.Dispose();
        _trayIcon.Dispose();
    }

    private void OnAvailablePacksChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(SpritePackLoader.RefreshSkins);
    }

    private void OnActivePackReloaded(object? sender, CharacterPackReloadedEventArgs e)
    {
        Dispatcher.BeginInvoke(_stage.InvalidateVisual);
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(SyncToPrimaryScreen);
    }

    private void SetWalkInsideTaskbar(bool insideTaskbar)
    {
        _walkInsideTaskbar = insideTaskbar;
        SyncToPrimaryScreen();

        string label = insideTaskbar ? "📌 Ngồi trên thanh Taskbar!" : "⬆️ Đứng mép trên Taskbar!";
        _world.SpawnFloatingText(_world.MainCat.X, _world.MainCat.HeadTopY - 22, label, Color.FromRgb(42, 112, 168));
        _world.Sound.PlayPoke();
    }

    private void SetSpanAllScreens(bool spanAllScreens)
    {
        _spanAllScreens = spanAllScreens;
        SyncToPrimaryScreen();

        string label = spanAllScreens ? "🖥️ Chạy trên tất cả màn hình!" : "🖥️ Chỉ chạy màn hình chính!";
        _world.SpawnFloatingText(_world.MainCat.X, _world.MainCat.HeadTopY - 22, label, Color.FromRgb(56, 132, 198));
        _world.Sound.PlayPoke();
    }

    private void SyncToPrimaryScreen()
    {
        if (_spanAllScreens)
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

        var (bands, primaryFloorY) = Win32Interop.GetMonitorFloorBandsInWindowDips(this, _walkInsideTaskbar, _spanAllScreens);
        _world.UpdateStageBounds(Width, Height, primaryFloorY, bands);
    }

    private void OnCompositionRendering(object? sender, EventArgs e)
    {
        if (Visibility != Visibility.Visible)
            return;

        double now = _clock.Elapsed.TotalSeconds;
        double dt = now - _lastFrameSeconds;
        _lastFrameSeconds = now;
        if (dt <= 0)
            return;

        // Keep pet at the outermost topmost layer (above all apps & Taskbar),
        // automatically yielding right underneath any open taskbar/tray popup menu.
        if (now - _lastTopmostSyncSeconds > 0.15)
        {
            _lastTopmostSyncSeconds = now;
            Win32Interop.EnsureAboveTaskbar(this);
        }

        Point cursor = Win32Interop.GetCursorPositionInDips(this);
        _world.CursorPos = cursor;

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

        _world.Step(dt);
        _stage.InvalidateVisual();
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

        _stage.ReleaseMouseCapture();
        _world.EndPointerInteraction(wasClickWithoutDrag: !_pointerMovedBeyondThreshold);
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

    private void TogglePetVisibility()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (Visibility == Visibility.Visible)
            {
                _bubbleMenu.HideMenu();
                Hide();
            }
            else
            {
                Show();
                Win32Interop.EnsureAboveTaskbar(this);
            }
        });
    }

    private void LaunchPetStudio()
    {
        string activePackDir = Path.Combine(
            SpritePackLoader.Manager.CharactersRootDirectory,
            _world.CurrentSkin.Id);
        StudioLaunchResult result = _studioLauncher.Launch(activePackDir);
        string message = result.Succeeded
            ? "🎨 Đang mở XiaoheiPetStudio..."
            : (result.ErrorMessage ?? "Không thể mở XiaoheiPetStudio.");
        Color color = result.Succeeded ? Color.FromRgb(56, 132, 198) : Color.FromRgb(198, 64, 82);
        _world.SpawnFloatingText(_world.MainCat.X, _world.MainCat.HeadTopY - 22, message, color);
    }

    private void ExitApplication()
    {
        Dispatcher.BeginInvoke(() =>
        {
            _isExiting = true;
            Close();
            Application.Current?.Shutdown();
        });
    }
}
