using System.ComponentModel;
using System.Diagnostics;

namespace XiaoheiDesktopPet.Characters;

public sealed class StudioStarter : IStudioStarter
{
    private readonly List<Process> _started = new();

    public bool Start(ProcessStartInfo startInfo)
    {
        Process? process = Process.Start(startInfo);
        if (process == null)
        {
            return false;
        }

        _started.Add(process);
        return true;
    }

    // Asked to close like its own X button, so that it can ask about unsaved work.
    public void CloseStarted()
    {
        foreach (Process process in _started)
        {
            try
            {
                bool isAsked = process.CloseMainWindow();
                bool isStillStarting = !isAsked && (process.MainWindowHandle == IntPtr.Zero);
                if (isStillStarting)
                {
                    process.Kill();
                }
            }
            catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
            {
                Trace.TraceWarning($"Studio was not closed: {exception.Message}");
            }

            process.Dispose();
        }

        _started.Clear();
    }
}
