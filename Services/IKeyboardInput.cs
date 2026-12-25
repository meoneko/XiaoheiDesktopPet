using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

public interface IKeyboardInput : IDisposable
{
    // Raised on the input's own thread, so a handler must not wait for the UI thread.
    event Action<KeyStroke>? Stroked;

    void Start();

    void Stop();
}
