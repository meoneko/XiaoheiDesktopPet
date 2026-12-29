using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

public interface IForegroundAppSource : IDisposable
{
    nint Window { get; }

    event Action? Changed;

    // Safe to call from any thread.
    ForegroundApp Describe(nint window);

    WindowShape Shape(nint window);

    // In physical pixels, as Shape is.
    StageCover CoverAbove(nint window);

    void Start();

    // Can be started again.
    void Stop();
}
