using System;
using System.Threading;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class StaThreadTests
{
    [Fact]
    public void A_second_body_waits_until_the_first_has_finished()
    {
        using var firstEntered = new ManualResetEventSlim();
        using var releaseFirst = new ManualResetEventSlim();
        using var secondEntered = new ManualResetEventSlim();
        var first = new Thread(() => StaThread.Run(() =>
        {
            firstEntered.Set();
            releaseFirst.Wait();
        }));
        var second = new Thread(() => StaThread.Run(secondEntered.Set));

        first.Start();
        firstEntered.Wait();
        second.Start();
        // Long enough for an unguarded second body to get in; a guarded one cannot, however slow the machine.
        bool overlapped = secondEntered.Wait(TimeSpan.FromMilliseconds(500));
        releaseFirst.Set();
        first.Join();
        second.Join();

        Assert.False(overlapped);
    }
}
