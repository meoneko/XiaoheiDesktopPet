using System.Diagnostics;
using System.Runtime.InteropServices;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Lightweight low-level Windows keyboard hook (WH_KEYBOARD_LL) used solely to trigger
/// cute pet bounce animations and optional typing sound effects while the user works.
/// Never records, logs, or transmits keystrokes.
/// </summary>
public sealed class GlobalKeyboardHook : IKeyboardInput
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    private readonly LowLevelKeyboardProc _proc;
    private readonly HashSet<int> _pressedKeys = new();
    private IntPtr _hookId = IntPtr.Zero;
    private bool _disposed;

    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Deliberately carries no key identity, so no subscriber can show or store what was typed.
    /// </summary>
    public event Action? KeyPressed;

    public GlobalKeyboardHook()
    {
        _proc = HookCallback;
    }

    public void Start()
    {
        if (_hookId != IntPtr.Zero)
            return;

        using var currentProcess = Process.GetCurrentProcess();
        using var currentModule = currentProcess.MainModule;
        IntPtr moduleHandle = currentModule != null
            ? GetModuleHandle(currentModule.ModuleName)
            : IntPtr.Zero;

        _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, moduleHandle, 0);
    }

    public void Stop()
    {
        if (_hookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
        _pressedKeys.Clear();
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int vkCode = Marshal.ReadInt32(lParam);

            if (wParam == (IntPtr)WM_KEYUP || wParam == (IntPtr)WM_SYSKEYUP)
            {
                _pressedKeys.Remove(vkCode);
            }
            else if (IsEnabled && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN))
            {
                // Ignore auto-repeat while a key is held down, and skip standalone modifier keys
                // (Shift/Ctrl/Alt/Win — e.g. holding Shift for Slingshot or Alt+Tab).
                if (_pressedKeys.Add(vkCode) && !IsModifierKey(vkCode))
                {
                    KeyPressed?.Invoke();
                }
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private static bool IsModifierKey(int vkCode) => vkCode is
        0x10 or 0x11 or 0x12 or        // VK_SHIFT, VK_CONTROL, VK_MENU (Alt)
        0xA0 or 0xA1 or                // VK_LSHIFT, VK_RSHIFT
        0xA2 or 0xA3 or                // VK_LCONTROL, VK_RCONTROL
        0xA4 or 0xA5 or                // VK_LMENU, VK_RMENU
        0x5B or 0x5C;                  // VK_LWIN, VK_RWIN

    public void Dispose()
    {
        if (_disposed)
            return;
        Stop();
        _disposed = true;
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
}
