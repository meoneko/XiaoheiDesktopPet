using System.Diagnostics;
using XiaoheiDesktopPet.Characters;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeStudioStarter : IStudioStarter
{
    public ProcessStartInfo? LastStartInfo { get; private set; }
    public bool IsOpen { get; private set; }

    public bool Start(ProcessStartInfo startInfo)
    {
        LastStartInfo = startInfo;
        IsOpen = true;
        return true;
    }

    public void CloseStarted() => IsOpen = false;
}
