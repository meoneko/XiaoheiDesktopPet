using System.Drawing;
using System.Runtime.InteropServices;

namespace XiaoheiDesktopPet.DeskStage;

internal static class NativeMethods
{
    private const int DWM_BB_ENABLE = 0x1;
    private const int DWM_BB_BLURREGION = 0x2;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const uint LWA_ALPHA = 0x2;
    private const byte Opaque = 255;
    private const int LockShortcutId = 1;
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_SHIFT = 0x0004;
    private const uint MOD_NOREPEAT = 0x4000;
    private const uint LockShortcutKey = 'K';
    private static readonly nint HWND_BOTTOM = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct BlurBehind
    {
        public int Flags;
        public bool Enable;
        public nint Region;
        public bool TransitionOnMaximized;
    }

    // Blur behind an empty region is what lets the desktop show through where the page draws nothing.
    public static void MakeTransparent(nint window)
    {
        nint emptyRegion = CreateRectRgn(0, 0, -1, -1);
        var blur = new BlurBehind { Flags = DWM_BB_ENABLE | DWM_BB_BLURREGION, Enable = true, Region = emptyRegion };
        DwmEnableBlurBehindWindow(window, ref blur);
        DeleteObject(emptyRegion);
    }

    public static void SendToBottom(nint window)
        => SetWindowPos(window, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    // Leaves the other styles, the click-through ones among them, as they are.
    public static void SetNoActivate(nint window, bool refusesFocus)
    {
        int style = GetWindowLong(window, GWL_EXSTYLE);
        SetWindowLong(window, GWL_EXSTYLE, refusesFocus ? style | WS_EX_NOACTIVATE : style & ~WS_EX_NOACTIVATE);
    }

    // A layered window that is also transparent passes every click to what is beneath it.
    public static void SetClickThrough(nint window, bool isClickThrough)
    {
        int style = GetWindowLong(window, GWL_EXSTYLE);
        int wanted = isClickThrough ? style | WS_EX_TRANSPARENT | WS_EX_LAYERED : style & ~WS_EX_TRANSPARENT;
        if (wanted == style)
        {
            return;
        }

        SetWindowLong(window, GWL_EXSTYLE, wanted);
        if (isClickThrough && ((style & WS_EX_LAYERED) == 0))
        {
            SetLayeredWindowAttributes(window, 0, Opaque, LWA_ALPHA);
        }
    }

    public static PointF? CursorWithin(nint window)
    {
        if (!GetCursorPos(out Point cursor) || !GetWindowRect(window, out NativeRect area))
        {
            return null;
        }

        Rectangle bounds = area.ToRectangle();
        return bounds.Contains(cursor)
            ? new PointF((cursor.X - bounds.Left) / (float)bounds.Width, (cursor.Y - bounds.Top) / (float)bounds.Height)
            : null;
    }

    public static Rectangle? BoundsOf(nint window)
        => GetWindowRect(window, out NativeRect area) ? area.ToRectangle() : null;

    // False when another application holds the combination.
    public static bool HoldLockShortcut(nint window)
        => RegisterHotKey(window, LockShortcutId, MOD_CONTROL | MOD_ALT | MOD_SHIFT | MOD_NOREPEAT, LockShortcutKey);

    public static void ReleaseLockShortcut(nint window) => UnregisterHotKey(window, LockShortcutId);

    // Windows lets a process that did not get the last input take the front only through the thread that has it.
    public static void TakeForeground(nint window)
    {
        if (SetForegroundWindow(window))
        {
            return;
        }

        uint owner = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        uint current = GetCurrentThreadId();
        AttachThreadInput(current, owner, true);
        SetForegroundWindow(window);
        AttachThreadInput(current, owner, false);
    }

    [DllImport("user32.dll")]
    public static extern nint SetThreadDpiAwarenessContext(nint context);

    [DllImport("user32.dll")]
    public static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(nint window, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(nint window, int index, int value);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(nint window, uint key, byte alpha, uint flags);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out NativeRect area);

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint window, int id);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint thread, uint other, bool isAttached);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("dwmapi.dll")]
    private static extern int DwmEnableBlurBehindWindow(nint window, ref BlurBehind blur);

    [DllImport("gdi32.dll")]
    private static extern nint CreateRectRgn(int left, int top, int right, int bottom);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint handle);
}
