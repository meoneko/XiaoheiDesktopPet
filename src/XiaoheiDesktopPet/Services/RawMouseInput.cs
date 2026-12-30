using System.Runtime.InteropServices;
using System.Windows.Interop;
using XiaoheiDesktopPet.Models;
using PointF = System.Drawing.PointF;

namespace XiaoheiDesktopPet.Services;

// Raw Input, so that no low-level mouse hook can slow the mouse down or be dropped by Windows.
public sealed class RawMouseInput : IMouseInput
{
    private const int WM_INPUT = 0x00FF;
    private const uint RID_INPUT = 0x10000003;
    private const uint RIDEV_REMOVE = 0x00000001;
    private const uint RIDEV_INPUTSINK = 0x00000100;
    private const ushort GenericDesktopPage = 0x01;
    private const ushort MouseUsage = 0x02;
    private const ushort WheelFlag = 0x0400;
    private static readonly IntPtr MessageOnlyParent = new(-3);

    private static readonly (ushort Flag, string Button, bool IsDown)[] ButtonFlags =
    {
        (0x0001, "left", true), (0x0002, "left", false),
        (0x0004, "right", true), (0x0008, "right", false),
        (0x0010, "middle", true), (0x0020, "middle", false)
    };

    private HwndSource? _window;

    public event Action<MouseStroke>? Stroked;

    public void Start()
    {
        if (_window != null)
        {
            return;
        }

        var parameters = new HwndSourceParameters("Mouse input") { ParentWindow = MessageOnlyParent, WindowStyle = 0 };
        _window = new HwndSource(parameters);
        _window.AddHook(OnMessage);
        Register(RIDEV_INPUTSINK, _window.Handle);
    }

    public void Stop()
    {
        if (_window == null)
        {
            return;
        }

        Register(RIDEV_REMOVE, IntPtr.Zero);
        _window.Dispose();
        _window = null;
    }

    public void Dispose() => Stop();

    public PointF? ReadPointer() => Win32Screen.CursorOnMonitor();

    private static void Register(uint flags, IntPtr target)
    {
        var devices = new[]
        {
            new RAWINPUTDEVICE { UsagePage = GenericDesktopPage, Usage = MouseUsage, Flags = flags, Target = target }
        };
        RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
    }

    private IntPtr OnMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message != WM_INPUT)
        {
            return IntPtr.Zero;
        }

        uint size = (uint)Marshal.SizeOf<RAWINPUT>();
        uint headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
        if (GetRawInputData(lParam, RID_INPUT, out RAWINPUT input, ref size, headerSize) == uint.MaxValue)
        {
            return IntPtr.Zero;
        }

        foreach ((ushort flag, string button, bool isDown) in ButtonFlags)
        {
            if ((input.ButtonFlags & flag) != 0)
            {
                Stroked?.Invoke(new MouseStroke(button, isDown, Wheel: 0));
            }
        }

        if ((input.ButtonFlags & WheelFlag) != 0)
        {
            Stroked?.Invoke(new MouseStroke(Button: null, IsDown: false, unchecked((short)input.ButtonData)));
        }

        return IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTDEVICE
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public IntPtr Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTHEADER
    {
        public uint Type;
        public uint Size;
        public IntPtr Device;
        public IntPtr WParam;
    }

    // The header and a RAWMOUSE, the only kind registered for.
    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUT
    {
        public RAWINPUTHEADER Header;
        public ushort MouseFlags;
        public ushort Reserved;
        public ushort ButtonFlags;
        public ushort ButtonData;
        public uint RawButtons;
        public int LastX;
        public int LastY;
        public uint ExtraInformation;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devices, uint count, uint size);

    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(
        IntPtr rawInput, uint command, out RAWINPUT data, ref uint size, uint headerSize);
}
