using System.Runtime.InteropServices;
using System.Text;
using XiaoheiDesktopPet.Models;
using PointF = System.Drawing.PointF;

namespace XiaoheiDesktopPet.Services;

internal static class Win32Screen
{
    private const int WS_CAPTION = 0x00C00000;
    private const int WS_THICKFRAME = 0x00040000;
    // Overlays with these can be see-through, so they hide nothing for certain.
    private const int SeeThroughStyles = WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_NOREDIRECTIONBITMAP;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_NOREDIRECTIONBITMAP = 0x00200000;
    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const int MaxClassLength = 256;
    private const int MaxWindowsAbove = 512;
    private static readonly IntPtr PerMonitorAwareV2 = new(-4);

    private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr context, ref Win32Interop.RECT bounds, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int Size;
        public Win32Interop.RECT Monitor;
        public Win32Interop.RECT Work;
        public uint Flags;
    }

    public static WindowShape ShapeOf(nint window)
        => window == IntPtr.Zero ? default : InPhysicalPixels(() => Read(window));

    public static PointF? CursorOnMonitor()
        => InPhysicalPixels<PointF?>(() =>
        {
            var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
            if (!GetCursorPos(out Win32Interop.POINT cursor)
                || !GetMonitorInfo(MonitorFromPoint(cursor, MONITOR_DEFAULTTONEAREST), ref info))
            {
                return null;
            }

            Rect monitor = ToRect(info.Monitor);
            if ((monitor.Width <= 0) || (monitor.Height <= 0))
            {
                return null;
            }

            return new PointF(
                (float)((cursor.X - monitor.Left) / monitor.Width), (float)((cursor.Y - monitor.Top) / monitor.Height));
        });

    public static StageCover CoverAbove(nint stageWindow, bool allMonitors)
        => InPhysicalPixels(() => new StageCover(Monitors(allMonitors), WindowsAbove(stageWindow)));

    // Otherwise Windows scales the answers for a screen whose scale differs from the primary one.
    private static T InPhysicalPixels<T>(Func<T> read)
    {
        IntPtr previous = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
        try
        {
            return read();
        }
        finally
        {
            if (previous != IntPtr.Zero)
            {
                SetThreadDpiAwarenessContext(previous);
            }
        }
    }

    private static WindowShape Read(nint window)
    {
        var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        if (!Win32Interop.GetWindowRect(window, out Win32Interop.RECT bounds)
            || !GetMonitorInfo(MonitorFromWindow(window, MONITOR_DEFAULTTONEAREST), ref info))
        {
            return default;
        }

        int style = Win32Interop.GetWindowLong(window, Win32Interop.GWL_STYLE);
        int exStyle = Win32Interop.GetWindowLong(window, Win32Interop.GWL_EXSTYLE);
        Win32ForegroundApp.GetWindowThreadProcessId(window, out uint processId);
        return new WindowShape(
            ToRect(bounds),
            ToRect(info.Monitor),
            ClassNameOf(window),
            IsMaximized: IsZoomed(window),
            HasFrame: ((style & WS_CAPTION) == WS_CAPTION) || ((style & WS_THICKFRAME) != 0),
            IsOwnProcess: processId == Environment.ProcessId,
            IsSeeThrough: (exStyle & SeeThroughStyles) != 0);
    }

    public static string ClassNameOf(nint window)
    {
        var className = new StringBuilder(MaxClassLength);
        Win32Interop.GetClassName(window, className, className.Capacity);
        return className.ToString();
    }

    private static List<Rect> Monitors(bool allMonitors)
    {
        var monitors = new List<Rect>();
        EnumDisplayMonitors(
            IntPtr.Zero,
            IntPtr.Zero,
            (IntPtr monitor, IntPtr context, ref Win32Interop.RECT bounds, IntPtr data) =>
            {
                // The primary monitor is the one at the origin.
                if (allMonitors || ((bounds.Left == 0) && (bounds.Top == 0)))
                {
                    monitors.Add(ToRect(bounds));
                }

                return true;
            },
            IntPtr.Zero);
        return monitors;
    }

    private static List<WindowShape> WindowsAbove(nint stageWindow)
    {
        var windows = new List<WindowShape>();
        IntPtr current = Win32Interop.GetTopWindow(IntPtr.Zero);
        for (int seen = 0; (current != IntPtr.Zero) && (current != stageWindow) && (seen < MaxWindowsAbove); seen++)
        {
            if (Win32Interop.IsWindowVisible(current) && !IsIconic(current) && !Win32Interop.IsCloaked(current))
            {
                windows.Add(Read(current));
            }

            current = Win32Interop.GetWindow(current, Win32Interop.GW_HWNDNEXT);
        }

        // A walk that never met the stage says nothing about what is above it.
        if (current != stageWindow)
        {
            windows.Clear();
        }

        return windows;
    }

    private static Rect ToRect(Win32Interop.RECT rect)
        => new(rect.Left, rect.Top, Math.Max(0, rect.Right - rect.Left), Math.Max(0, rect.Bottom - rect.Top));

    [DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out Win32Interop.POINT point);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(Win32Interop.POINT point, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(IntPtr context, IntPtr clip, MonitorEnumProc callback, IntPtr data);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsZoomed(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr window);
}
