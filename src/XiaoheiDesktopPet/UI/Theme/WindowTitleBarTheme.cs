using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace XiaoheiDesktopPet.UI.Theme;

internal static class WindowTitleBarTheme
{
    private const int DwmwaUseImmersiveDarkMode = 20;

    public static void Apply(Window window, FluentThemeMode mode)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        int useDarkMode = mode == FluentThemeMode.Dark ? 1 : 0;
        _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref useDarkMode, sizeof(int));
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd,
        int attribute,
        ref int attributeValue,
        int attributeSize);
}
