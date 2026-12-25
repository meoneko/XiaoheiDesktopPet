using System;
using System.Diagnostics;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeProcessStarter : IProcessStarter
{
    public ProcessStartInfo? Started { get; private set; }
    public Exception? Failure { get; set; }

    public bool Start(ProcessStartInfo startInfo)
    {
        if (Failure != null)
        {
            throw Failure;
        }

        Started = startInfo;
        // The shell hands a folder to an Explorer that is already running and reports no new process.
        return false;
    }
}
