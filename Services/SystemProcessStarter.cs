using System.Diagnostics;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Production <see cref="IProcessStarter"/> that spawns an independent OS process.
/// </summary>
public sealed class SystemProcessStarter : IProcessStarter
{
    public bool Start(ProcessStartInfo startInfo)
    {
        ArgumentNullException.ThrowIfNull(startInfo);
        using Process? process = Process.Start(startInfo);
        return process != null;
    }
}
