using XiaoheiDesktopPet.Runtime;
using Rectangle = System.Drawing.Rectangle;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeCompanionOverlay : ICompanionOverlay
{
    public Rectangle? Area { get; private set; }
    public bool IsShown { get; private set; }
    public bool IsClosed { get; private set; }
    public int KeepOnTopCount { get; private set; }

    public void Follow(Rectangle desk)
    {
        Area = desk;
        IsShown = true;
    }

    public void Hide() => IsShown = false;

    public void KeepOnTop() => KeepOnTopCount++;

    public void Close()
    {
        IsShown = false;
        IsClosed = true;
    }
}
