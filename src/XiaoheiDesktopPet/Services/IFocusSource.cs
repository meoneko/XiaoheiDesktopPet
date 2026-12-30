using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

public interface IFocusSource
{
    // Raised on any thread when the keyboard focus moves.
    event Action? Moved;

    // The control with the keyboard as Windows itself knows it: asks no app, safe from any thread.
    nint FocusedControl(nint window);

    // Returns at once; the answer arrives later on another thread, or never.
    void Check(nint window, bool styleOnly, Action<FieldAnswer> answer);

    void Start();

    void Stop();
}
