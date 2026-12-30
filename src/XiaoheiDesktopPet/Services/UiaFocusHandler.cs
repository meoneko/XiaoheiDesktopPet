using System.Runtime.InteropServices;

namespace XiaoheiDesktopPet.Services;

[ComVisible(true)]
public sealed class UiaFocusHandler : IUiaFocusChangedHandler
{
    private readonly Action _moved;

    public UiaFocusHandler(Action moved)
    {
        _moved = moved;
    }

    // The sender is left alone: asking it anything would be a call into the app.
    public int HandleFocusChangedEvent(IntPtr sender)
    {
        _moved();
        return 0;
    }
}
