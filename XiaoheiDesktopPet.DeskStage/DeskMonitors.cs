using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace XiaoheiDesktopPet.DeskStage;

// Read under a per-monitor thread context, or the numbers of a scaled monitor are not its pixels.
internal static class DeskMonitors
{
    private const uint MONITORINFOF_PRIMARY = 1;
    private const int MDT_EFFECTIVE_DPI = 0;

    private delegate bool MonitorCallback(nint monitor, nint deviceContext, nint rectangle, nint data);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public readonly Rectangle ToRectangle() => Rectangle.FromLTRB(Left, Top, Right, Bottom);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string Device;
    }

    public static IReadOnlyList<DeskMonitor> All()
    {
        var monitors = new List<DeskMonitor>();
        EnumDisplayMonitors(0, 0, (handle, _, _, _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (GetMonitorInfo(handle, ref info))
            {
                GetDpiForMonitor(handle, MDT_EFFECTIVE_DPI, out uint dpi, out _);
                monitors.Add(new DeskMonitor(
                    info.Device,
                    info.Monitor.ToRectangle(),
                    info.Work.ToRectangle(),
                    (int)dpi,
                    (info.Flags & MONITORINFOF_PRIMARY) != 0));
            }

            return true;
        }, 0);
        return monitors;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(nint deviceContext, nint clip, MonitorCallback callback, nint data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint monitor, int type, out uint dpiX, out uint dpiY);
}
