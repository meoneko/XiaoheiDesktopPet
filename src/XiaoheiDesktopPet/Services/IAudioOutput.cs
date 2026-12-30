using System.Threading;

namespace XiaoheiDesktopPet.Services;

// Used by the audio thread only. Every call may be slow, and none throws for a missing or lost device.
public interface IAudioOutput
{
    int QueuedBlocks { get; }
    bool TryOpen(EventWaitHandle blockFinished);
    bool TryWrite(short[] block);
    void Close();
}
