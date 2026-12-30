using XiaoheiDesktopPet.Models;
using PointF = System.Drawing.PointF;

namespace XiaoheiDesktopPet.Services;

public interface IMouseInput : IDisposable
{
    // Raised on the UI thread.
    event Action<MouseStroke>? Stroked;

    void Start();

    // Can be started again.
    void Stop();

    // The cursor as fractions of the monitor it is on.
    PointF? ReadPointer();
}
