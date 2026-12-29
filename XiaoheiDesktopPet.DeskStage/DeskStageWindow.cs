using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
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

    private DeskForm? _form;
    private CoreWebView2Controller? _controller;
    private Action? _onOpened;
    private Action<DeskStageFailure>? _onFailed;
    private nint _previousForeground;
    private int _browserProcessId;
    private bool _isCounted;
    private bool _isClosed;

    public event Action<string>? MessageReceived;

    public DeskStageWindow(string userDataFolder, string pageFolder, Action<nint> keepOnTop)
    {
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
            CoreWebView2Environment environment = await CoreWebView2Environment.CreateAsync(null, _userDataFolder);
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

    public void KeepOnTop()
    {
        if (!_isClosed && (_form != null))
        {
            _keepOnTop(_form.Handle);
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
        CloseController(_controller);
        if (_form != null)
        {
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
        FitPage();
        controller.IsVisible = true;
        ReturnFocus();
        Load(controller.CoreWebView2);
    }

    private DeskForm CreateForm()
    {
        var form = new DeskForm();
        nint window = form.Handle;
        form.Bounds = DeskPlacement.BottomRight(NativeMethods.PrimaryWorkArea(), NativeMethods.GetDpiForWindow(window));
        NativeMethods.MakeTransparent(window);
        form.DpiChanged += OnDpiChanged;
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

    // Opening takes the keyboard from the app in use; a window the user moved to meanwhile is left alone.
    private void ReturnFocus()
    {
        if ((_form != null) && (NativeMethods.GetForegroundWindow() == _form.Handle))
        {
            NativeMethods.SetForegroundWindow(_previousForeground);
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
        _form!.Bounds = new Rectangle(e.SuggestedRectangle.Location, DeskPlacement.SizeAt(e.DeviceDpiNew));
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        using (ThreadDpi.PerMonitor())
        {
            _form!.Bounds = DeskPlacement.BottomRight(
                NativeMethods.PrimaryWorkArea(), NativeMethods.GetDpiForWindow(_form.Handle));
        }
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

    private static void EndBrowserIfItStays(int processId)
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

    private static void EndAfterTimeout(Process browser)
    {
        using (browser)
        {
            try
            {
                if (!browser.WaitForExit(BrowserExitTimeoutMilliseconds) && (Volatile.Read(ref _openWindows) == 0))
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
