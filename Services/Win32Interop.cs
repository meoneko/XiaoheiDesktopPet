using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Win32 P/Invoke helpers for:
/// - Staying strictly above the Windows Taskbar (Shell_TrayWnd) without stealing focus
/// - Detecting exact Taskbar bounds (even when resized or moved)
/// - DPI-aware global cursor tracking and Shift-key / mouse-button state detection
/// </summary>
public static class Win32Interop
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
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
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    /// <summary>
    /// Configures the WPF overlay window so it stays hidden from Alt+Tab,
    /// sits above the Windows Taskbar, and never steals keyboard focus from user apps.
    /// </summary>
    public static void ConfigureDesktopOverlayWindow(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
            return;

        int exStyle = GetWindowLong(handle, GWL_EXSTYLE);
        exStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        SetWindowLong(handle, GWL_EXSTYLE, exStyle);

        EnsureAboveTaskbar(window);
    }

    /// <summary>
    /// Re-asserts HWND_TOPMOST without activating the window so the pet remains rendered
    /// cleanly ON TOP of the Windows Taskbar (Shell_TrayWnd) even after clicking Start or tray icons.
    /// </summary>
    public static void EnsureAboveTaskbar(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
            return;

        SetWindowPos(handle, HWND_TOPMOST, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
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
