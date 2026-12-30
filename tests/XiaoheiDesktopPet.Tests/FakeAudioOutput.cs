using System;
using System.Collections.Generic;
using System.Threading;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeAudioOutput : IAudioOutput
{
    public bool DeviceMissing { get; set; }
    public bool WritesFail { get; set; }
    public bool Records { get; set; } = true;
    public List<short> Written { get; } = new();
    public int OpenCount { get; private set; }
    public int CloseCount { get; private set; }
    public bool IsOpen { get; private set; }
    public int QueuedBlocks { get; private set; }
    public int MostQueuedBlocks { get; private set; }
    public ManualResetEventSlim Opening { get; } = new();
    public ManualResetEventSlim Closed { get; } = new();
    // Set to make opening hang until it is signalled, as a broken driver can.
    public ManualResetEventSlim? Release { get; set; }
    public Action? WhileOpening { get; set; }

    public bool TryOpen(EventWaitHandle blockFinished)
    {
        Opening.Set();
        Release?.Wait();
        WhileOpening?.Invoke();
        if (DeviceMissing)
        {
            return false;
        }

        OpenCount++;
        IsOpen = true;
        return true;
    }

    public bool TryWrite(short[] block)
    {
        if (WritesFail)
        {
            return false;
        }

        if (Records)
        {
            Written.AddRange(block);
        }

        QueuedBlocks++;
        MostQueuedBlocks = Math.Max(MostQueuedBlocks, QueuedBlocks);
        return true;
    }

    public void Close()
    {
        CloseCount++;
        IsOpen = false;
        QueuedBlocks = 0;
        Closed.Set();
    }

    public void FinishBlocks() => QueuedBlocks = 0;
}
