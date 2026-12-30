using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using XiaoheiDesktopPet.Platform;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class SingleInstanceLockTests : IDisposable
{
    private static readonly TimeSpan SignalTimeout = TimeSpan.FromSeconds(10);
    private readonly TemporaryDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void A_second_launch_is_refused_and_brings_the_first_one_forward()
    {
        using var broughtForward = new ManualResetEventSlim();
        using SingleInstanceLock? first = SingleInstanceLock.TryAcquire(_temp.Path);
        Assert.NotNull(first);

        SingleInstanceLock? second = SingleInstanceLock.TryAcquire(_temp.Path);
        first.OnSecondLaunch(broughtForward.Set);

        Assert.Null(second);
        Assert.True(broughtForward.Wait(SignalTimeout));
    }

    [Fact]
    public void Another_spelling_of_the_same_folder_shares_the_lock()
    {
        using SingleInstanceLock? first = SingleInstanceLock.TryAcquire(_temp.Path);

        string respelled = _temp.Path.ToUpperInvariant() + Path.DirectorySeparatorChar;

        Assert.Null(SingleInstanceLock.TryAcquire(respelled));
    }

    [Fact]
    public void A_lock_given_back_knows_when_the_next_pet_has_it()
    {
        SingleInstanceLock first = SingleInstanceLock.TryAcquire(_temp.Path)!;
        Assert.False(first.IsTakenOver);
        first.Dispose();
        Assert.False(first.IsTakenOver);

        using SingleInstanceLock? next = SingleInstanceLock.TryAcquire(_temp.Path);

        Assert.True(first.IsTakenOver);
    }

    [Fact]
    public void A_copy_in_another_folder_can_still_run()
    {
        using SingleInstanceLock? first = SingleInstanceLock.TryAcquire(_temp.File("one"));
        using SingleInstanceLock? second = SingleInstanceLock.TryAcquire(_temp.File("two"));

        Assert.NotNull(first);
        Assert.NotNull(second);
    }

    [Fact]
    public void A_lock_left_by_a_killed_process_does_not_block_the_next_launch()
    {
        var start = new ProcessStartInfo("powershell.exe")
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-Command");
        start.ArgumentList.Add(
            $"$held = [Threading.EventWaitHandle]::new($false, 'AutoReset', '{SingleInstanceLock.NameFor(_temp.Path)}'); "
            + "'held'; Start-Sleep 60");
        using Process holder = Process.Start(start) ?? throw new InvalidOperationException("PowerShell did not start.");
        try
        {
            Assert.Equal("held", holder.StandardOutput.ReadLine());
            Assert.Null(SingleInstanceLock.TryAcquire(_temp.Path));
        }
        finally
        {
            holder.Kill();
            holder.WaitForExit();
        }

        using SingleInstanceLock? next = SingleInstanceLock.TryAcquire(_temp.Path);

        Assert.NotNull(next);
    }
}
