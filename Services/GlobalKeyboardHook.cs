using System.Runtime.InteropServices;
using System.Threading;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

// Key codes stay in memory: nothing is recorded, logged or transmitted.
public sealed class GlobalKeyboardHook : IKeyboardInput
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;
    private const uint WM_QUIT = 0x0012;
    private const uint KeyDownMessage = 0x8001;
    private const uint KeyUpMessage = 0x8002;
    private const uint PM_NOREMOVE = 0;
    private static readonly TimeSpan ExitTimeout = TimeSpan.FromSeconds(2);

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    // Held in a field, or the garbage collector would free the callback Windows still calls.
    private readonly LowLevelKeyboardProc _proc;
    private Thread? _thread;
    private uint _threadId;

    public event Action<KeyStroke>? Stroked;

    public GlobalKeyboardHook()
    {
        _proc = HookCallback;
    }

    public void Start()
    {
        if (_thread != null)
        {
            return;
        }

        var ready = new ManualResetEventSlim();
        _thread = new Thread(() => RunMessageLoop(ready)) { IsBackground = true, Name = "Keyboard hook" };
        _thread.Start();
        ready.Wait();
    }

    public void Stop()
    {
        if (_thread == null)
        {
            return;
        }

        PostThreadMessage(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        _thread.Join(ExitTimeout);
        _thread = null;
    }

    public void Dispose() => Stop();

    private void RunMessageLoop(ManualResetEventSlim ready)
    {
        // Creates this thread's message queue, so that Stop cannot post before there is one.
        PeekMessage(out _, IntPtr.Zero, 0, 0, PM_NOREMOVE);
        _threadId = GetCurrentThreadId();
        IntPtr hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
        ready.Set();

        while (GetMessage(out MSG message, IntPtr.Zero, 0, 0) > 0)
        {
            if (message.Message is KeyDownMessage or KeyUpMessage)
            {
                Stroked?.Invoke(new KeyStroke((int)message.WParam, message.Message == KeyDownMessage, message.LParam));
            }
        }

        // Only the thread that installed a hook may remove it.
        if (hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(hook);
        }
    }

    // Windows drops a slow hook, so this only queues: the message queue of its own thread is the queue.
    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int message = (int)wParam;
            bool isDown = message is WM_KEYDOWN or WM_SYSKEYDOWN;
            if (isDown || (message is WM_KEYUP or WM_SYSKEYUP))
            {
                // The window in front now is the one this key is going to.
                PostThreadMessage(
                    _threadId,
                    isDown ? KeyDownMessage : KeyUpMessage,
                    Marshal.ReadInt32(lParam),
                    GetForegroundWindow());
            }
        }

        return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr Hwnd;
        public uint Message;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int PointX;
        public int PointY;
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint min, uint max, uint remove);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
}
