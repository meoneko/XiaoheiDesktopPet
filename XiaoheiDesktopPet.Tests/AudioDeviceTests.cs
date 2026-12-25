using System;
using System.Linq;
using System.Threading;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class AudioDeviceTests
{
    private static readonly TimeSpan DeadlockTimeout = TimeSpan.FromSeconds(10);

    private readonly SoundRig _rig = new();

    private FakeAudioOutput Output => _rig.Output;

    [Fact]
    public void Without_a_device_nothing_fails_and_sound_returns_once_there_is_one()
    {
        Output.DeviceMissing = true;
        _rig.Sound.PlayAlert();
        Assert.Empty(_rig.PlayOut());

        Output.DeviceMissing = false;
        _rig.Sound.PlayPoke();

        // Only the new sound: the one asked for while there was no device is not played late.
        Assert.Equal(SoundRig.Mixed(sound => sound.PlayPoke()).Length, PlayedAfterLeadIn().Length);
    }

    [Fact]
    public void A_device_lost_while_playing_is_closed_and_opened_again_for_the_next_sound()
    {
        _rig.Sound.PlayAlert();
        _rig.Player.Pump();
        Output.FinishBlocks();

        Output.WritesFail = true;
        _rig.Player.Pump();
        Assert.False(Output.IsOpen);

        Output.WritesFail = false;
        _rig.Sound.PlayPoke();

        Assert.NotEmpty(_rig.PlayOut());
        Assert.Equal(2, Output.OpenCount);
    }

    [Fact]
    public void A_device_that_stops_finishing_blocks_is_given_up_on()
    {
        _rig.Sound.PlayAlert();
        _rig.Player.Pump();

        _rig.Time.Advance(TimeSpan.FromSeconds(2.9));
        _rig.Player.Pump();
        Assert.True(Output.IsOpen);

        _rig.Time.Advance(TimeSpan.FromSeconds(0.1));
        _rig.Player.Pump();

        Assert.False(Output.IsOpen);
        Assert.Empty(_rig.PlayOut());
    }

    [Fact]
    public void After_a_very_slow_opening_only_the_alert_is_still_played()
    {
        Output.WhileOpening = () => _rig.Time.Advance(TimeSpan.FromSeconds(1));
        _rig.Sound.PlayKeyTap();
        _rig.Sound.PlayStrike();
        _rig.Sound.PlayAlert();

        short[] played = PlayedAfterLeadIn();

        Output.WhileOpening = null;
        Assert.Equal(SoundRig.Mixed(sound => sound.PlayAlert()), played);
    }

    [Fact]
    public void The_device_stays_open_through_a_short_pause_and_closes_after_a_long_one()
    {
        _rig.Sound.PlayPoke();
        _rig.PlayOut();

        _rig.Time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(TimeSpan.FromSeconds(2), _rig.Player.Pump());
        Assert.True(Output.IsOpen);

        _rig.Time.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(Timeout.InfiniteTimeSpan, _rig.Player.Pump());
        Assert.False(Output.IsOpen);
    }

    [Fact]
    public void The_first_sound_after_a_pause_is_complete_behind_a_short_silence()
    {
        _rig.Sound.PlayPoke();
        _rig.PlayOut();
        _rig.Time.Advance(TimeSpan.FromSeconds(3));
        _rig.Player.Pump();

        _rig.Sound.PlayPoke();
        short[] played = PlayedAfterLeadIn();

        Assert.All(Output.Written.Take(SoundRig.LeadInSamples), sample => Assert.Equal(0, sample));
        Assert.Equal(SoundRig.Mixed(sound => sound.PlayPoke()), played);
        Assert.Equal(2, Output.OpenCount);
    }

    [Fact]
    public void Little_is_queued_ahead_so_a_new_sound_starts_soon()
    {
        _rig.Sound.PlayAlert();

        _rig.Player.Pump();
        _rig.Player.Pump();

        Assert.Equal(AudioPlayer.MaxQueuedBlocks, Output.MostQueuedBlocks);
        double queuedMs = AudioPlayer.MaxQueuedBlocks * AudioPlayer.BlockSamples * 1000.0 / SoundWaves.SampleRate;
        Assert.InRange(queuedMs, 1, 40);
    }

    [Fact]
    public void A_minute_of_fast_typing_allocates_nothing()
    {
        const int BlocksPerMinute = 6000;
        const int PressEveryBlocks = 5;
        Output.Records = false;
        _rig.Sound.PlayKeyTap();
        _rig.Player.Pump();

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int block = 0; block < BlocksPerMinute; block++)
        {
            if ((block % PressEveryBlocks) == 0)
            {
                _rig.Sound.PlayKeyTap();
            }

            _rig.Player.Pump();
            Output.FinishBlocks();
            _rig.Time.Advance(TimeSpan.FromMilliseconds(10));
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.Equal(1, Output.OpenCount);
    }

    [Fact]
    public void Asking_for_a_sound_and_exiting_never_wait_for_a_hung_device()
    {
        using var release = new ManualResetEventSlim();
        Output.Release = release;
        _rig.Player.Start();
        _rig.Sound.PlayAlert();
        Assert.True(Output.Opening.Wait(DeadlockTimeout));

        // Each of these would block for ever if it waited for the audio thread.
        _rig.Sound.PlayKeyTap();
        _rig.Sound.Apply(new());
        _rig.Player.Dispose();
        _rig.Sound.PlayAlert();

        Assert.Equal(0, Output.OpenCount);
        release.Set();
    }

    [Fact]
    public void Exiting_closes_the_device_from_the_audio_thread()
    {
        _rig.Player.Start();
        _rig.Sound.PlayAlert();
        Assert.True(Output.Opening.Wait(DeadlockTimeout));

        _rig.Player.Dispose();

        Assert.True(Output.Closed.Wait(DeadlockTimeout));
        Assert.Equal(1, Output.OpenCount);
        Assert.Equal(1, Output.CloseCount);
    }

    private short[] PlayedAfterLeadIn()
    {
        _rig.PlayOut();
        return Output.Written.Skip(SoundRig.LeadInSamples).ToArray();
    }
}
