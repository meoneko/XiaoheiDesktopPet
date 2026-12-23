using System.Diagnostics;
using System.Runtime.InteropServices;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Lightweight low-level Windows keyboard hook (WH_KEYBOARD_LL) used solely to trigger
/// cute pet bounce animations and optional typing sound effects while the user works.
/// Never records, logs, or transmits keystrokes.
/// </summary>
public sealed class GlobalKeyboardHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    private readonly LowLevelKeyboardProc _proc;
    private IntPtr _hookId = IntPtr.Zero;
    private bool _disposed;

    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Fires on the UI dispatcher thread with a short display glyph (e.g., "A", "↵", "␣") when a key is pressed.
    /// </summary>
    public event Action<string>? KeyPressed;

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
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && IsEnabled && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN))
        {
            int vkCode = Marshal.ReadInt32(lParam);
            string label = MapDisplayLabel(vkCode);
            KeyPressed?.Invoke(label);
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private static string MapDisplayLabel(int vkCode)
    {
        if (vkCode >= 0x41 && vkCode <= 0x5A) // A-Z
            return ((char)vkCode).ToString();
        if (vkCode >= 0x30 && vkCode <= 0x39) // 0-9
            return ((char)vkCode).ToString();

        return vkCode switch
        {
            0x20 => "␣", // Space
            0x0D => "↵", // Enter
            0x08 => "⌫", // Backspace
            0x09 => "⇥", // Tab
            0x25 => "←",
            0x26 => "↑",
            0x27 => "→",
            0x28 => "↓",
            _ => "♪"
        };
    }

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
