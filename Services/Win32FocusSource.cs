using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

// Asks other apps only whether the focused field is a password field. Nothing else about them is read or kept.
public sealed class Win32FocusSource : IFocusSource
{
    private const int StyleIndex = -16;
    private const long PasswordStyle = 0x20;
    private const int MaxClassLength = 64;
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ExitTimeout = TimeSpan.FromMilliseconds(250);

    private BlockingCollection<Request>? _requests;
    private Thread? _thread;

    public event Action? Moved;

    public nint FocusedControl(nint window)
    {
        var info = new ThreadInfo { Size = Marshal.SizeOf<ThreadInfo>() };
        uint thread = GetWindowThreadProcessId(window, out _);
        return (thread != 0) && GetGUIThreadInfo(thread, ref info) ? info.Focus : 0;
    }

    public void Check(nint window, bool styleOnly, Action<FieldAnswer> answer)
        => _requests?.Add(new Request(window, styleOnly, answer));

    public void Start()
    {
        if (_thread != null)
        {
            return;
        }

        var requests = new BlockingCollection<Request>();
        _requests = requests;
        _thread = new Thread(() => Run(requests)) { IsBackground = true, Name = "Password field check" };
        _thread.Start();
    }

    // A call still waiting on an app ends by its own timeout, and the thread ends right after it.
    public void Stop()
    {
        if (_thread == null)
        {
            return;
        }

        _requests?.CompleteAdding();
        _requests = null;
        _thread.Join(ExitTimeout);
        _thread = null;
    }

    // Edit and rich edit controls, also those of WinForms, VB and Delphi. In other classes 0x20 means something else.
    public static bool IsEditClass(string className)
        => className.Equals("Edit", StringComparison.OrdinalIgnoreCase)
            || className.StartsWith("RichEdit", StringComparison.OrdinalIgnoreCase)
            || className.StartsWith("WindowsForms10.EDIT.", StringComparison.OrdinalIgnoreCase)
            || className.StartsWith("WindowsForms10.RichEdit", StringComparison.OrdinalIgnoreCase)
            || (className is "ThunderTextBox" or "ThunderRT5TextBox" or "ThunderRT6TextBox")
            || (className is "TEdit" or "TMaskEdit" or "TLabeledEdit" or "TDBEdit");

    private void Run(BlockingCollection<Request> requests)
    {
        using UiaClient? client = Connect(requests);
        foreach (Request queued in requests.GetConsumingEnumerable())
        {
            Request latest = queued;
            while (requests.TryTake(out Request newer))
            {
                latest = newer;
            }

            if (requests.IsAddingCompleted)
            {
                break;
            }

            latest.Answer(TryRead(client, latest));
        }
    }

    // Without focus events an earlier answer would outlive its field, so then UI Automation is not used at all:
    // only the Win32 style check is left, and every other field stays unchecked.
    private UiaClient? Connect(BlockingCollection<Request> requests)
    {
        UiaClient? client = null;
        try
        {
            client = new UiaClient(CallTimeout);
            // A thread still inside a call when Stop returned must not report into a later run.
            client.WatchFocus(() =>
            {
                if (!requests.IsAddingCompleted)
                {
                    Moved?.Invoke();
                }
            });
            return client;
        }
        catch (Exception)
        {
            client?.Dispose();
            return null;
        }
    }

    // An exception on this thread would end the whole app, for the sake of one unanswered field.
    private FieldAnswer TryRead(UiaClient? client, Request request)
    {
        try
        {
            return Read(client, request);
        }
        catch (Exception)
        {
            return new FieldAnswer(null, null);
        }
    }

    private FieldAnswer Read(UiaClient? client, Request request)
    {
        // Our own windows are never asked: the answer would need our UI thread, which may be waiting for this one.
        GetWindowThreadProcessId(request.Window, out uint processId);
        if (processId == Environment.ProcessId)
        {
            return new FieldAnswer(false, null);
        }

        nint control = FocusedControl(request.Window);
        string? identity = null;
        if (IsEdit(control))
        {
            identity = $"hwnd:{control}";
            if ((GetWindowLongPtr(control, StyleIndex) & PasswordStyle) != 0)
            {
                return new FieldAnswer(true, identity);
            }
        }

        if (request.StyleOnly)
        {
            return new FieldAnswer(false, identity);
        }

        if ((client != null) && client.TryReadFocused(out bool isPassword, out string? element))
        {
            // Focus can move during the call, and then this would describe one control with another's answer.
            return FocusedControl(request.Window) == control
                ? new FieldAnswer(isPassword, identity ?? element)
                : new FieldAnswer(null, null);
        }

        return new FieldAnswer(null, identity);
    }

    private static bool IsEdit(nint control)
    {
        var name = new StringBuilder(MaxClassLength);
        return (control != 0) && (GetClassName(control, name, name.Capacity) > 0) && IsEditClass(name.ToString());
    }

    private readonly record struct Request(nint Window, bool StyleOnly, Action<FieldAnswer> Answer);

    [StructLayout(LayoutKind.Sequential)]
    private struct ThreadInfo
    {
        public int Size;
        public int Flags;
        public nint Active;
        public nint Focus;
        public nint Capture;
        public nint MenuOwner;
        public nint MoveSize;
        public nint Caret;
        public int CaretLeft;
        public int CaretTop;
        public int CaretRight;
        public int CaretBottom;
    }

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetGUIThreadInfo(uint thread, ref ThreadInfo info);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint window, StringBuilder name, int maxCount);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint window, int index);
}
