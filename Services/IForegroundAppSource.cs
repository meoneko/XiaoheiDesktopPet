using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

public interface IForegroundAppSource : IDisposable
{
    nint Window { get; }

    event Action? Changed;

    // Safe to call from any thread.
    ForegroundApp Describe(nint window);

    void Start();
}
