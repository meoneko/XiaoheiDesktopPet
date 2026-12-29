using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Interop;
using XiaoheiDesktopPet.Models;
using WinForms = System.Windows.Forms;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Win32 P/Invoke helpers for:
/// - Keeping the pet as the outermost topmost overlay above all apps and the Taskbar,
///   while automatically yielding directly beneath open taskbar/tray popup menus
/// - Detecting exact Taskbar bounds (even when resized or moved)
/// - DPI-aware global cursor tracking and Shift-key / mouse-button state detection
/// </summary>
public static class Win32Interop
{
    internal const int GWL_STYLE = -16;
    internal const int GWL_EXSTYLE = -20;
    private const uint WS_POPUP = 0x80000000;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    internal const uint GW_HWNDNEXT = 2;
    private const int DWMWA_CLOAKED = 14;
    private const int VK_SHIFT = 0x10;
    private const int VK_LBUTTON = 0x01;
    private const int VK_ESCAPE = 0x1B;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern IntPtr GetTopWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    /// <summary>
    /// Configures the WPF overlay window so it stays hidden from Alt+Tab
    /// and never steals keyboard focus from user apps.
    /// </summary>
    public static void ConfigureDesktopOverlayWindow(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
            return;

        int exStyle = GetWindowLong(handle, GWL_EXSTYLE);
        exStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        SetWindowLong(handle, GWL_EXSTYLE, exStyle);
    }

    public static void SetClickThrough(Window window, bool isClickThrough)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        int exStyle = GetWindowLong(handle, GWL_EXSTYLE);
        exStyle = isClickThrough ? exStyle | WS_EX_TRANSPARENT : exStyle & ~WS_EX_TRANSPARENT;
        SetWindowLong(handle, GWL_EXSTYLE, exStyle);
    }

    /// <summary>
    /// Keeps the pet window at the very top of the Z-order (above all apps and the Taskbar).
    /// Whenever a taskbar/tray popup menu or system menu is open, places the menu as the
    /// outermost layer and keeps the pet immediately beneath that menu (still above all apps &amp; Taskbar).
    /// </summary>
    public static void EnsureAboveTaskbar(Window window) => RaiseAboveTaskbar(new WindowInteropHelper(window).Handle);

    // Right beneath the 2D pet while that is shown, so the two never take the top from each other.
    public static void KeepDeskStageOnTop(IntPtr deskStage, Window? desktopStage)
    {
        IntPtr above = desktopStage is { IsVisible: true }
            ? new WindowInteropHelper(desktopStage).Handle
            : IntPtr.Zero;
        if (above == IntPtr.Zero)
        {
            RaiseAboveTaskbar(deskStage);
        }
        else if ((GetWindow(above, GW_HWNDNEXT) != deskStage)
            || ((GetWindowLong(deskStage, GWL_EXSTYLE) & WS_EX_TOPMOST) == 0))
        {
            SetWindowPos(deskStage, above, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }
    }

    private static void RaiseAboveTaskbar(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
        {
            return;
        }

        IntPtr lowestOpenMenu = FindLowestVisibleTopmostMenu(handle);

        if (lowestOpenMenu != IntPtr.Zero)
        {
            // Ensure we are in the topmost band first, then sit immediately below the open menu.
            if ((GetWindowLong(handle, GWL_EXSTYLE) & WS_EX_TOPMOST) == 0)
            {
                SetWindowPos(handle, HWND_TOPMOST, 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
            }

            if (GetWindow(lowestOpenMenu, GW_HWNDNEXT) != handle)
            {
                SetWindowPos(handle, lowestOpenMenu, 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
            }
            return;
        }

        // No popup menu is open: keep the pet at the absolute outermost layer (above all apps & Taskbar).
        if (GetTopWindow(IntPtr.Zero) != handle || (GetWindowLong(handle, GWL_EXSTYLE) & WS_EX_TOPMOST) == 0)
        {
            SetWindowPos(handle, HWND_TOPMOST, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }
    }

    private static IntPtr FindLowestVisibleTopmostMenu(IntPtr selfHwnd)
    {
        IntPtr lowestMenu = IntPtr.Zero;
        IntPtr current = GetTopWindow(IntPtr.Zero);
        var classBuf = new StringBuilder(128);
        int guard = 0;

        while (current != IntPtr.Zero && guard++ < 128)
        {
            int exStyle = GetWindowLong(current, GWL_EXSTYLE);
            if ((exStyle & WS_EX_TOPMOST) == 0)
                break; // Reached the end of the topmost Z-order band

            if (current != selfHwnd && IsVisiblePopupMenu(current, classBuf))
            {
                lowestMenu = current;
            }

            current = GetWindow(current, GW_HWNDNEXT);
        }

        return lowestMenu;
    }

    internal static bool IsCloaked(IntPtr hwnd)
        => (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0) && (cloaked != 0);

    private static bool IsVisiblePopupMenu(IntPtr hwnd, StringBuilder classBuf)
    {
        if (!IsWindowVisible(hwnd))
            return false;

        if (IsCloaked(hwnd))
            return false;

        if (!GetWindowRect(hwnd, out RECT r) || r.Right - r.Left <= 4 || r.Bottom - r.Top <= 4)
            return false;

        classBuf.Clear();
        if (GetClassName(hwnd, classBuf, classBuf.Capacity) <= 0)
            return false;

        string cls = classBuf.ToString();

        // Standard Win32 context menus, tray overflow popups, and Windows 11 modern XAML menus/flyouts
        if (cls is "#32768"
            or "NotifyIconOverflowWindow"
            or "TopLevelWindowForOverflowXamlIsland"
            or "Xaml_WindowedPopupClass"
            or "Windows.UI.Core.CoreWindow")
        {
            return true;
        }

        // WinForms ContextMenuStrip & submenus (and similar popup menus from tray apps)
        if (cls.StartsWith("WindowsForms10.Window.", StringComparison.Ordinal))
        {
            uint style = unchecked((uint)GetWindowLong(hwnd, GWL_STYLE));
            if ((style & WS_POPUP) != 0)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Computes per-monitor taskbar floor bands converted into window-local DIPs.
    /// Supports both multi-monitor virtual desktop spanning and single primary-screen mode.
    /// </summary>
    public static (List<MonitorFloorBand> Bands, double PrimaryFloorY) GetMonitorFloorBandsInWindowDips(
        Window window,
        bool walkInsideTaskbar,
        bool spanAllScreens)
    {
        var source = PresentationSource.FromVisual(window);
        Matrix? transform = source?.CompositionTarget?.TransformFromDevice;

        Point ToWindowDip(double devX, double devY)
        {
            Point dip = transform.HasValue
                ? transform.Value.Transform(new Point(devX, devY))
                : new Point(devX, devY);
            return new Point(dip.X - window.Left, dip.Y - window.Top);
        }

        var screens = spanAllScreens
            ? WinForms.Screen.AllScreens
            : new[] { WinForms.Screen.PrimaryScreen ?? WinForms.Screen.AllScreens[0] };

        // Check actual Shell_TrayWnd bounds for the primary screen when available
        IntPtr trayHwnd = FindWindow("Shell_TrayWnd", null);
        RECT primaryTrayPx = default;
        bool hasPrimaryTrayRect = trayHwnd != IntPtr.Zero
                                  && GetWindowRect(trayHwnd, out primaryTrayPx)
                                  && primaryTrayPx.Right > primaryTrayPx.Left
                                  && primaryTrayPx.Bottom > primaryTrayPx.Top;
        RECT trayPx = primaryTrayPx;

        var bands = new List<MonitorFloorBand>(screens.Length);
        double primaryFloorY = Math.Max(120, window.Height - 2.0);

        foreach (var screen in screens)
        {
            var b = screen.Bounds;
            var w = screen.WorkingArea;

            Point bTL = ToWindowDip(b.Left, b.Top);
            Point bBR = ToWindowDip(b.Right, b.Bottom);
            Point wBR = ToWindowDip(w.Right, w.Bottom);

            double taskbarTop = wBR.Y < bBR.Y - 4.0 ? wBR.Y : bBR.Y - 40.0;
            double taskbarBottom = bBR.Y;

            if (screen.Primary && hasPrimaryTrayRect)
            {
                Point tTL = ToWindowDip(trayPx.Left, trayPx.Top);
                Point tBR = ToWindowDip(trayPx.Right, trayPx.Bottom);
                taskbarTop = tTL.Y;
                taskbarBottom = tBR.Y;
            }

            double floorY = walkInsideTaskbar
                ? Math.Clamp(taskbarBottom - 2.0, bTL.Y + 120.0, window.Height - 2.0)
                : Math.Clamp(taskbarTop + 3.0, bTL.Y + 120.0, window.Height - 36.0);

            bands.Add(new MonitorFloorBand(bTL.X, bBR.X, bTL.Y, floorY, screen.Primary));

            if (screen.Primary)
                primaryFloorY = floorY;
        }

        if (bands.Count == 0)
        {
            Rect taskbar = GetTaskbarBoundsInDips(window);
            double floorY = walkInsideTaskbar
                ? Math.Clamp(taskbar.Bottom - window.Top - 2.0, 120, window.Height - 2.0)
                : Math.Clamp(taskbar.Top - window.Top + 3.0, 120, window.Height - 36.0);
            bands.Add(new MonitorFloorBand(0, window.Width, 0, floorY, true));
            primaryFloorY = floorY;
        }

        bands.Sort((a, b) => a.Left.CompareTo(b.Left));
        return (bands, primaryFloorY);
    }

    /// <summary>
    /// Returns the primary Windows Taskbar rectangle converted into WPF DIPs.
    /// Falls back to <see cref="SystemParameters.WorkArea"/> if Shell_TrayWnd is unavailable.
    /// </summary>
    public static Rect GetTaskbarBoundsInDips(Window window)
    {
        IntPtr trayHwnd = FindWindow("Shell_TrayWnd", null);
        if (trayHwnd != IntPtr.Zero && GetWindowRect(trayHwnd, out RECT r) && r.Right > r.Left && r.Bottom > r.Top)
        {
            var source = PresentationSource.FromVisual(window);
            if (source?.CompositionTarget != null)
            {
                var transform = source.CompositionTarget.TransformFromDevice;
                Point tl = transform.Transform(new Point(r.Left, r.Top));
                Point br = transform.Transform(new Point(r.Right, r.Bottom));
                return new Rect(tl, br);
            }

            return new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
        }

        // Fallback using WorkArea
        Rect work = SystemParameters.WorkArea;
        double h = Math.Max(40, SystemParameters.PrimaryScreenHeight - work.Bottom);
        return new Rect(0, SystemParameters.PrimaryScreenHeight - h, SystemParameters.PrimaryScreenWidth, h);
    }

    /// <summary>
    /// Returns the global mouse cursor position converted into WPF DIPs relative to <paramref name="window"/>.
    /// </summary>
    public static Point GetCursorPositionInDips(Window window)
    {
        if (!GetCursorPos(out POINT pt))
            return new Point(window.ActualWidth / 2, window.ActualHeight / 2);

        var source = PresentationSource.FromVisual(window);
        if (source?.CompositionTarget != null)
        {
            Point dip = source.CompositionTarget.TransformFromDevice.Transform(new Point(pt.X, pt.Y));
            return new Point(dip.X - window.Left, dip.Y - window.Top);
        }

        return new Point(pt.X - window.Left, pt.Y - window.Top);
    }

    public static bool IsShiftPressed() => (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;

    public static bool IsLeftMouseDown() => (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;

    public static bool IsEscapePressed() => (GetAsyncKeyState(VK_ESCAPE) & 0x8000) != 0;
}
