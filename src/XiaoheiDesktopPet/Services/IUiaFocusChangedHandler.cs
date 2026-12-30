using System.Runtime.InteropServices;

namespace XiaoheiDesktopPet.Services;

// UIAutomationClient.h's IUIAutomationFocusChangedEventHandler. Public, or COM cannot call it.
[ComVisible(true)]
[Guid("c270f6b5-5c69-4290-9745-7a7f97169468")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IUiaFocusChangedHandler
{
    [PreserveSig]
    int HandleFocusChangedEvent(IntPtr sender);
}
