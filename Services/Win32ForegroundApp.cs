using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

// Window titles are never read: they can hold secrets.
public sealed class Win32ForegroundApp : IForegroundAppSource
{
    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint WINEVENT_OUTOFCONTEXT = 0;
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const int MaxPathLength = 1024;
    private const int MaxClassLength = 64;
    private const string ClassicConsoleClass = "ConsoleWindowClass";
    // Store apps sit in a window of this host; the app itself owns a child window.
    private const string StoreAppHost = "ApplicationFrameHost";

    private delegate void WinEventProc(
        IntPtr hook, uint eventType, IntPtr window, int objectId, int childId, uint thread, uint time);

    private delegate bool EnumChildProc(IntPtr window, IntPtr parameter);

    private readonly WinEventProc _onForeground;
    private IntPtr _eventHook;

    public nint Window => GetForegroundWindow();

    public event Action? Changed;

    public Win32ForegroundApp()
    {
        _onForeground = (_, _, _, _, _, _, _) => Changed?.Invoke();
    }

    // The events arrive through the message loop of the calling thread.
    public void Start()
    {
        if (_eventHook == IntPtr.Zero)
        {
            _eventHook = SetWinEventHook(
                EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _onForeground, 0, 0,
                WINEVENT_OUTOFCONTEXT);
        }
    }

    public ForegroundApp Describe(nint window)
    {
        if (window == IntPtr.Zero)
        {
            return default;
        }

        GetWindowThreadProcessId(window, out uint processId);
        string? name = ProcessName(processId);
        if (string.Equals(name, StoreAppHost, StringComparison.OrdinalIgnoreCase))
        {
            name = HostedAppName(window, processId);
        }

        var windowClass = new StringBuilder(MaxClassLength);
        GetClassName(window, windowClass, windowClass.Capacity);
        return new ForegroundApp(name, windowClass.ToString() == ClassicConsoleClass);
    }

    public WindowShape Shape(nint window) => Win32Screen.ShapeOf(window);

    public void Dispose()
    {
        if (_eventHook != IntPtr.Zero)
        {
            UnhookWinEvent(_eventHook);
            _eventHook = IntPtr.Zero;
        }
    }

    // The limited query also works on apps that run as administrator.
    private static string? ProcessName(uint processId)
    {
        IntPtr process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        if (process == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var path = new StringBuilder(MaxPathLength);
            uint length = (uint)path.Capacity;
            return QueryFullProcessImageName(process, 0, path, ref length)
                ? Path.GetFileNameWithoutExtension(path.ToString())
                : null;
        }
        finally
        {
            CloseHandle(process);
        }
    }

    private static string? HostedAppName(nint hostWindow, uint hostProcessId)
    {
        uint appProcessId = 0;
        EnumChildWindows(
            hostWindow,
            (child, _) =>
            {
                GetWindowThreadProcessId(child, out uint childProcessId);
                if (childProcessId == hostProcessId)
                {
                    return true;
                }

                appProcessId = childProcessId;
                return false;
            },
            IntPtr.Zero);
        return appProcessId == 0 ? null : ProcessName(appProcessId);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int maxCount);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumChildWindows(IntPtr parent, EnumChildProc callback, IntPtr parameter);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(
        uint eventMin, uint eventMax, IntPtr module, WinEventProc callback, uint processId, uint threadId, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWinEvent(IntPtr hook);

    [DllImport("kernel32.dll")]
    private static extern IntPtr OpenProcess(uint access, bool inheritHandle, uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref uint size);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}
