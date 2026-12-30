using System.Diagnostics;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Injectable seam for launching external processes so launcher behavior can be tested headless.
/// </summary>
public interface IProcessStarter
{
    bool Start(ProcessStartInfo startInfo);
}
