using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace XiaoheiDesktopPet.DeskStage;

public sealed class DeskStageWindow : IDeskStage
{
    // Leaves a second of the five within which every browser process has to be gone.
    private const int BrowserExitTimeoutMilliseconds = 4000;
    // One browser process serves every window of a data folder, so it is only ended once none is left.
    private static int _openWindows;

    private readonly string _userDataFolder;
    private readonly string _pageFolder;
    private readonly Action<nint> _keepOnTop;
    private readonly Func<ContextMenuStrip> _createMenu;
    private readonly Func<bool> _isTakenOver;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;

    private DeskForm? _form;
    private CoreWebView2Controller? _controller;
    private Action? _onOpened;
    private Action<DeskStageFailure>? _onFailed;
    private ContextMenuStrip? _menu;
    private DeskPlace? _place;
    private int _zoom = DeskPlacement.FullZoom;
    private DeskLayout _layout;
    private Size? _activitySize;
    private WandForm? _wand;
    // The screen of the game in play.
    private string? _wandMonitor;
    private nint _previousForeground;
    private int _browserProcessId;
    private bool _isCounted;
    private bool _isClosed;
    private bool _isPlacing;
    private bool _isShown;

    public bool IsLockShortcutTaken { get; private set; }
    public nint Handle => (_isClosed || (_form == null)) ? 0 : _form.Handle;

    public Rectangle? Bounds => (_isShown && (Handle != 0)) ? NativeMethods.BoundsOf(Handle) : null;

    public event Action<string>? MessageReceived;
    public event Action<DeskPlace>? Moved;
    public event Action? LockShortcutPressed;

    public DeskStageWindow(
        string userDataFolder,
        string pageFolder,
        Action<nint> keepOnTop,
        Func<ContextMenuStrip> createMenu,
        Func<bool> isTakenOver)
    {
        _isTakenOver = isTakenOver;
        _createMenu = createMenu;
        _userDataFolder = userDataFolder;
        _pageFolder = pageFolder;
        _keepOnTop = keepOnTop;
    }

    public async void Open(Action onOpened, Action<DeskStageFailure> onFailed)
    {
        _onOpened = onOpened;
        _onFailed = onFailed;
        if (!File.Exists(Path.Combine(_pageFolder, DeskPage.EntryFile)))
        {
            Fail(DeskStageFailure.PageMissing);
            return;
        }

        try
        {
            _isCounted = true;
            Interlocked.Increment(ref _openWindows);
            _previousForeground = NativeMethods.GetForegroundWindow();
            // An activity is opened from a menu of the host, so its sounds cannot wait for a click in the page.
            var options = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
            CoreWebView2Environment environment =
                await CoreWebView2Environment.CreateAsync(null, _userDataFolder, options);
            if (!_isClosed)
            {
                await ShowPageAsync(environment);
            }
        }
        catch (WebView2RuntimeNotFoundException)
        {
            Fail(DeskStageFailure.RuntimeMissing);
        }
        catch (Exception)
        {
            // Anything else gets the one retry a crash gets.
            Fail(DeskStageFailure.Crashed);
        }
    }

    public void Place(DeskPlace? place, int zoom, DeskLayout layout)
    {
        _place = place;
        _zoom = zoom;
        _layout = layout;
        ApplyPlace();
    }

    public void Resize(Size? size)
    {
        if (size != _activitySize)
        {
            _activitySize = size;
            ApplyPlace();
        }
    }

    public void HoldKeyboard(bool isHeld, bool takeNow)
    {
        if (_isClosed || (_form == null) || (_form.TakesKeyboard == isHeld))
        {
            return;
        }

        if (isHeld)
        {
            // The app in use now is the one to return to.
            ReturnFocus();
            _form.TakesKeyboard = true;
            // Asked once. When Windows refuses, the page shows that it is not listening and a click mends it.
            // The click that chose free play was on the page, whose process is the browser's, hence TakeForeground.
            if (takeNow)
            {
                NativeMethods.TakeForeground(_form.Handle);
                FocusPage();
            }
        }
        else
        {
            _form.TakesKeyboard = false;
            ReturnFocus();
        }
    }

    public void StartWand()
    {
        if (_isClosed || (_form == null) || (_wand != null))
        {
            return;
        }

        using (ThreadDpi.PerMonitor())
        {
            _wandMonitor = DeskPlacement.Nearest(_form.Bounds, DeskMonitors.All()).Name;
            _wand = new WandForm();
        }
    }

    public WandView? UpdateWand(bool isPlaying)
    {
        if (_isClosed || (_form == null) || (_wand == null))
        {
            return null;
        }

        using (ThreadDpi.PerMonitor())
        {
            DeskMonitor monitor = WandMonitor();
            Point? pointer = isPlaying && NativeMethods.GetCursorPos(out Point cursor) ? cursor : null;
            if ((pointer is Point at) && monitor.Bounds.Contains(at) && (_menu is not { Visible: true }))
            {
                _wand.Follow(at, monitor.Dpi);
            }
            else
            {
                _wand.Conceal();
            }

            return DeskPlacement.View(_form.Bounds, pointer, monitor);
        }
    }

    public void MoveWand(PointF place)
    {
        if (_isClosed || (_form == null) || (_wand == null))
        {
            return;
        }

        using (ThreadDpi.PerMonitor())
        {
            Point corner = DeskPlacement.Roam(place, _form.Size, WandMonitor());
            if (corner != _form.Location)
            {
                _form.Location = corner;
                _controller?.NotifyParentWindowPositionChanged();
            }
        }
    }

    public void EndWand()
    {
        if (_wand == null)
        {
            return;
        }

        _wand.Dispose();
        _wand = null;
        ApplyPlace();
        _controller?.NotifyParentWindowPositionChanged();
    }

    public PointF? ReadPointer()
    {
        if (_isClosed || (_form == null) || !_form.Visible || _form.IsBeingMoved)
        {
            return null;
        }

        if (_menu is not { Visible: true })
        {
            ReturnFocus();
        }

        using (ThreadDpi.PerMonitor())
        {
            return NativeMethods.CursorWithin(_form.Handle);
        }
    }

    public void SetClickThrough(bool isClickThrough)
    {
        if (!_isClosed && (_form != null))
        {
            NativeMethods.SetClickThrough(_form.Handle, isClickThrough);
        }
    }

    // Posted, so the menu is made outside the per-monitor context of this window and matches the tray menu.
    public void OpenMenu() => _dispatcher.BeginInvoke(ShowMenu);

    public void KeepOnTop()
    {
        // Raising the window now would put it over its own menu.
        if (!_isClosed && (_form != null) && (_menu is not { Visible: true }))
        {
            _keepOnTop(_form.Handle);
            // Raised after the cat, so that the wand is over it.
            if (_wand is { IsUp: true })
            {
                _keepOnTop(_wand.Handle);
            }
        }
    }

    public void Post(string json)
    {
        if (_isClosed || (_controller == null))
        {
            return;
        }

        try
        {
            _controller.CoreWebView2.PostWebMessageAsJson(json);
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException)
        {
            // The browser is gone; ProcessFailed handles that.
        }
    }

    public void Close()
    {
        if (_isClosed)
        {
            return;
        }

        _isClosed = true;
        if (_isCounted)
        {
            Interlocked.Decrement(ref _openWindows);
        }

        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _menu?.Close();
        // Before the window goes, or Windows would pick which app gets the keyboard.
        HandBack();
        _wand?.Dispose();
        _wand = null;
        CloseController(_controller);
        if (_form != null)
        {
            NativeMethods.ReleaseLockShortcut(_form.Handle);
            _form.Dispose();
        }

        EndBrowserIfItStays(_browserProcessId);
    }

    private async Task ShowPageAsync(CoreWebView2Environment environment)
    {
        Task<CoreWebView2Controller> creation;
        using (ThreadDpi.PerMonitor())
        {
            _form = CreateForm();
            creation = environment.CreateCoreWebView2ControllerAsync(_form.Handle);
        }

        CoreWebView2Controller controller = await creation;
        int browserProcessId = (int)controller.CoreWebView2.BrowserProcessId;
        if (_isClosed)
        {
            CloseController(controller);
            EndBrowserIfItStays(browserProcessId);
            return;
        }

        _controller = controller;
        _browserProcessId = browserProcessId;
        controller.DefaultBackgroundColor = Color.Transparent;
        controller.CoreWebView2.Settings.IsNonClientRegionSupportEnabled = true;
        FitPage();
        controller.IsVisible = true;
        ReturnFocus();
        Load(controller.CoreWebView2);
    }

    private DeskForm CreateForm()
    {
        var form = new DeskForm();
        nint window = form.Handle;
        // Before the first bounds: a monitor of another scale answers them with a change of DPI.
        form.DpiChanged += OnDpiChanged;
        PutInPlace(form);
        NativeMethods.MakeTransparent(window);
        // Until the page says what is under the cursor, nothing of the window takes a click.
        NativeMethods.SetClickThrough(window, true);
        IsLockShortcutTaken = !NativeMethods.HoldLockShortcut(window);
        form.ShortcutPressed += () => _dispatcher.BeginInvoke(() => LockShortcutPressed?.Invoke());
        form.MenuRequested += OpenMenu;
        // A click on the title area or the end of a menu brings the window up without the page having the keys.
        form.Activated += (_, _) => FocusPage();
        form.Moved += OnMoved;
        form.SizeChanged += (_, _) => FitPage();
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        form.Show();
        // Not on top until the owner of window order says so, so it never opens over a fullscreen app.
        NativeMethods.SendToBottom(window);
        return form;
    }

    private void Load(CoreWebView2 page)
    {
        CoreWebView2Settings settings = page.Settings;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.AreDefaultContextMenusEnabled = false;
        settings.AreDevToolsEnabled = false;
        settings.AreHostObjectsAllowed = false;
        settings.IsStatusBarEnabled = false;
        settings.IsZoomControlEnabled = false;
        page.SetVirtualHostNameToFolderMapping(DeskPage.HostName, _pageFolder, CoreWebView2HostResourceAccessKind.Deny);
        page.NavigationStarting += (_, e) => e.Cancel = !DeskPage.IsOwnOrigin(e.Uri);
        page.FrameNavigationStarting += (_, e) => e.Cancel = !DeskPage.IsOwnOrigin(e.Uri);
        page.NewWindowRequested += (_, e) => e.Handled = true;
        page.WebMessageReceived += OnWebMessageReceived;
        page.ProcessFailed += OnProcessFailed;
        page.NavigationCompleted += OnNavigationCompleted;
        page.Navigate(DeskPage.Url);
    }

    // Read again each time: a screen of the game can change its work area, or be unplugged.
    private DeskMonitor WandMonitor()
    {
        IReadOnlyList<DeskMonitor> monitors = DeskMonitors.All();
        return monitors.FirstOrDefault(monitor => monitor.Name == _wandMonitor)
            ?? DeskPlacement.Nearest(_form!.Bounds, monitors);
    }

    private void OnMoved()
    {
        // The window of an activity does not move, and its place is never the user's.
        if (_activitySize != null)
        {
            ApplyPlace();
            return;
        }

        _place = DeskPlacement.PlaceOf(_form!.Bounds, DeskMonitors.All());
        // A window dropped over an edge goes back on screen, and that is the place to remember.
        ApplyPlace();
        _place = DeskPlacement.PlaceOf(_form.Bounds, DeskMonitors.All());
        DeskPlace place = _place;
        _dispatcher.BeginInvoke(() => Moved?.Invoke(place));
    }

    private void ShowMenu()
    {
        if (_isClosed || (_form == null) || (_menu is { Visible: true }))
        {
            return;
        }

        nint window = _form.Handle;
        nint front = NativeMethods.GetForegroundWindow();
        nint previous = ((front == window) && !_form.TakesKeyboard) ? _previousForeground : front;
        ContextMenuStrip menu = _createMenu();
        _menu = menu;
        // Without the front, a click outside does not close a menu. It is held only while the menu is up.
        NativeMethods.TakeForeground(window);
        menu.Closed += (_, _) =>
        {
            nint closedOn = NativeMethods.GetForegroundWindow();
            if ((closedOn == window) || (closedOn == menu.Handle))
            {
                NativeMethods.SetForegroundWindow(previous);
            }
        };
        menu.Show(Control.MousePosition);
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        // Only the first load says whether the stage opened; a refused navigation later also ends here.
        ((CoreWebView2)sender!).NavigationCompleted -= OnNavigationCompleted;
        if (!e.IsSuccess)
        {
            Fail(DeskStageFailure.Crashed);
            return;
        }

        ReturnFocus();
        _isShown = true;
        _onOpened?.Invoke();
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (DeskPage.IsOwnOrigin(e.Source))
        {
            MessageReceived?.Invoke(e.WebMessageAsJson);
        }
    }

    private void OnProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        // The other kinds, the GPU process among them, are recovered by WebView2 itself.
        if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited
            or CoreWebView2ProcessFailedKind.RenderProcessExited)
        {
            Fail(DeskStageFailure.Crashed);
        }
    }

    private void Fail(DeskStageFailure failure)
    {
        if (!_isClosed)
        {
            _onFailed?.Invoke(failure);
        }
    }

    // Opening, a click or a drag can take the keyboard from the app in use.
    private void ReturnFocus()
    {
        if (_form == null)
        {
            return;
        }

        nint front = NativeMethods.GetForegroundWindow();
        (_previousForeground, bool isGivenBack) =
            DeskFocus.Judge(front, _form.Handle, _previousForeground, _form.TakesKeyboard);
        if (isGivenBack)
        {
            NativeMethods.SetForegroundWindow(_previousForeground);
        }
    }

    private void HandBack()
    {
        if (_form is { TakesKeyboard: true })
        {
            _form.TakesKeyboard = false;
            ReturnFocus();
        }
    }

    // The window in front is not enough: the browser has to be told that the keys are for the page.
    private void FocusPage()
    {
        if ((_controller == null) || (_form is not { TakesKeyboard: true })
            || (NativeMethods.GetForegroundWindow() != _form.Handle))
        {
            return;
        }

        try
        {
            _controller.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException)
        {
            // The browser is gone; ProcessFailed handles that.
        }
    }

    private void FitPage()
    {
        if ((_controller == null) || (_form == null))
        {
            return;
        }

        using (ThreadDpi.PerMonitor())
        {
            _controller.Bounds = new Rectangle(Point.Empty, _form.ClientSize);
        }
    }

    private void OnDpiChanged(object? sender, DpiChangedEventArgs e)
    {
        e.Cancel = true;
        // While the window is being put in its place, the size for the new scale is already being set.
        if (_activitySize != null)
        {
            if (!_isPlacing)
            {
                ApplyPlace();
            }
        }
        else if (!_isPlacing)
        {
            Size size = DeskPlacement.SizeAt(e.DeviceDpiNew, _zoom, _layout);
            ((Form)sender!).Bounds = new Rectangle(e.SuggestedRectangle.Location, size);
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => ApplyPlace();

    private void ApplyPlace()
    {
        if (_isClosed || (_form == null))
        {
            return;
        }

        using (ThreadDpi.PerMonitor())
        {
            PutInPlace(_form);
        }
    }

    private void PutInPlace(Form form)
    {
        _isPlacing = true;
        IReadOnlyList<DeskMonitor> monitors = DeskMonitors.All();
        Rectangle bounds = DeskPlacement.Restore(_place, monitors, _zoom, _layout);
        if (_activitySize is Size activity)
        {
            bounds = DeskPlacement.Enlarge(bounds, activity, monitors, _zoom, _layout);
        }

        form.Bounds = bounds;
        _isPlacing = false;
    }

    private static void CloseController(CoreWebView2Controller? controller)
    {
        try
        {
            controller?.Close();
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException)
        {
            // The browser is already gone, and the controller with it.
        }
    }

    private void EndBrowserIfItStays(int processId)
    {
        if (processId == 0)
        {
            return;
        }

        Process browser;
        try
        {
            browser = Process.GetProcessById(processId);
        }
        catch (ArgumentException)
        {
            return;
        }

        // A foreground thread, so that quitting the pet waits for it too.
        new Thread(() => EndAfterTimeout(browser)).Start();
    }

    // A pet started since then may already use this browser, which serves every process of its data folder.
    private void EndAfterTimeout(Process browser)
    {
        using (browser)
        {
            try
            {
                if (!browser.WaitForExit(BrowserExitTimeoutMilliseconds)
                    && (Volatile.Read(ref _openWindows) == 0)
                    && !_isTakenOver())
                {
                    browser.Kill(entireProcessTree: true);
                }
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
            {
                // It exited between the wait and the kill.
            }
        }
    }
}
