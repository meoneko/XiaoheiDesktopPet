using System;
using System.Linq;
using XiaoheiDesktopPet.Audio;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class SoundChannelTests
{
    // Peaks of the sounds as they were before channels had a volume.
    private const int PokePeak = 3422;
    private const int LowestSoftPopPeak = 2613;
    private const int HighestSoftPopPeak = 2630;
    private const int RecallSamples = 3528;
    // What everything else may add to an alert: a fifth of full scale.
    private const int MostBesideAlert = 6553;

    private readonly SoundRig _rig = new();

    [Fact]
    public void Full_volume_sounds_as_loud_as_before()
    {
        _rig.Sound.PlayKeyTap();
        Assert.InRange(SoundRig.Peak(_rig.PlayOut()), LowestSoftPopPeak, HighestSoftPopPeak);

        _rig.Sound.PlayPoke();
        Assert.Equal(PokePeak, SoundRig.Peak(_rig.PlayOut()));
    }

    [Fact]
    public void A_channel_volume_changes_that_channel_only()
    {
        short[] alert = SoundRig.Mixed(sound => sound.PlayAlert());
        _rig.Sound.Apply(new PetSettings { EffectsSound = new SoundLevel(50) });

        _rig.Sound.PlayPoke();
        Assert.Equal(PokePeak / 2, SoundRig.Peak(_rig.PlayOut()));

        _rig.Sound.PlayKeyTap();
        Assert.InRange(SoundRig.Peak(_rig.PlayOut()), LowestSoftPopPeak, HighestSoftPopPeak);

        _rig.Sound.PlayAlert();
        Assert.Equal(SoundRig.Peak(alert), SoundRig.Peak(_rig.PlayOut()));
    }

    [Theory]
    [InlineData(SoundChannel.Typing)]
    [InlineData(SoundChannel.Effects)]
    [InlineData(SoundChannel.Alerts)]
    public void Muting_a_channel_silences_that_channel_only(SoundChannel muted)
    {
        var silent = new SoundLevel(Muted: true);
        var settings = new PetSettings();
        _rig.Sound.Apply(muted switch
        {
            SoundChannel.Typing => settings with { TypingSound = silent },
            SoundChannel.Effects => settings with { EffectsSound = silent },
            _ => settings with { AlertSound = silent }
        });

        var heard = new (SoundChannel Channel, Action Play)[]
        {
            (SoundChannel.Typing, _rig.Sound.PlayKeyTap),
            (SoundChannel.Effects, _rig.Sound.PlayStrike),
            (SoundChannel.Alerts, _rig.Sound.PlayAlert)
        };

        foreach ((SoundChannel channel, Action play) in heard)
        {
            play();
            Assert.Equal(channel == muted, _rig.PlayOut().Length == 0);
        }
    }

    [Fact]
    public void A_new_volume_reaches_a_sound_that_is_already_playing()
    {
        _rig.Sound.PlayAlert();
        _rig.Player.Pump();
        _rig.Output.FinishBlocks();

        _rig.Sound.Apply(new PetSettings { AlertSound = new SoundLevel(Muted: true) });

        Assert.Empty(_rig.PlayOut());
    }

    [Fact]
    public void Sounds_play_together_instead_of_cutting_each_other_off()
    {
        short[] poke = SoundRig.Mixed(sound => sound.PlayPoke());
        short[] recall = SoundRig.Mixed(sound => sound.PlayRecall());

        short[] both = SoundRig.Mixed(sound =>
        {
            sound.PlayRecall();
            sound.PlayPoke();
        });

        Assert.Equal(recall.Select((sample, i) => (short)(sample + At(poke, i))), both);
    }

    [Fact]
    public void Other_sounds_step_back_while_an_alert_plays()
    {
        short[] alert = SoundRig.Mixed(sound => sound.PlayAlert());
        short[] poke = SoundRig.Mixed(sound => sound.PlayPoke());

        short[] both = SoundRig.Mixed(sound =>
        {
            sound.PlayAlert();
            sound.PlayPoke();
        });

        int[] added = both.Select((sample, i) => sample - alert[i]).ToArray();
        Assert.InRange(added.Max(Math.Abs), (PokePeak / 2) - 1, (PokePeak / 2) + 1);
        Assert.All(added.Select((sample, i) => sample - (At(poke, i) / 2)), rest => Assert.InRange(rest, -1, 1));
    }

    [Fact]
    public void An_alert_during_fast_typing_is_heard_in_full()
    {
        const int PressEveryBlocks = 6;
        short[] alert = SoundRig.Mixed(sound => sound.PlayAlert());

        _rig.Sound.PlayAlert();
        for (int step = 0; step * AudioPlayer.BlockSamples < alert.Length; step++)
        {
            if ((step % PressEveryBlocks) == 0)
            {
                _rig.Sound.PlayKeyTap();
            }

            _rig.Player.Pump();
            _rig.Output.FinishBlocks();
        }

        short[] heard = _rig.Output.Written.Skip(SoundRig.LeadInSamples).ToArray();
        Assert.True(heard.Length >= alert.Length);
        // Whatever is not the alert is no louder than one key tap, so no part of the alert is missing.
        int[] typing = heard.Select((sample, i) => Math.Abs(sample - At(alert, i))).ToArray();
        Assert.InRange(typing.Max(), 1, HighestSoftPopPeak);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void With_every_voice_busy_an_effect_gives_way_and_never_the_alert(bool alertFirst)
    {
        short[] alert = SoundRig.Mixed(sound => sound.PlayAlert());

        short[] crowded = SoundRig.Mixed(sound =>
        {
            if (alertFirst)
            {
                sound.PlayAlert();
            }

            for (int i = 0; i < 3 * SoundMixer.VoiceCount; i++)
            {
                sound.PlayRecall();
            }

            if (!alertFirst)
            {
                sound.PlayAlert();
            }
        });

        Assert.Equal(alert.Length, crowded.Length);
        Assert.All(crowded.Select((sample, i) => Math.Abs(sample - alert[i])), rest => Assert.True(rest <= MostBesideAlert));
        const int AfterTheEffects = RecallSamples + AudioPlayer.BlockSamples;
        Assert.Equal(alert.Skip(AfterTheEffects), crowded.Skip(AfterTheEffects));
    }

    [Fact]
    public void Alerts_filling_every_voice_are_not_cut_for_anything()
    {
        static void Alerts(SoundSynthesizer sound)
        {
            for (int i = 0; i < SoundMixer.VoiceCount; i++)
            {
                sound.PlayAlert();
            }
        }

        short[] alone = SoundRig.Mixed(Alerts);

        short[] crowded = SoundRig.Mixed(sound =>
        {
            Alerts(sound);
            sound.PlayPoke();
            sound.PlayKeyTap();
            sound.PlayAlert();
        });

        Assert.Equal(alone, crowded);
    }

    [Fact]
    public void A_loud_pile_up_is_clamped_instead_of_wrapping_around()
    {
        short[] one = SoundRig.Mixed(sound => sound.PlayRecall());

        short[] eight = SoundRig.Mixed(sound =>
        {
            for (int i = 0; i < SoundMixer.VoiceCount; i++)
            {
                sound.PlayRecall();
            }
        });

        Assert.Equal(
            one.Select(sample => (short)Math.Clamp(sample * SoundMixer.VoiceCount, short.MinValue, short.MaxValue)),
            eight);
        Assert.Contains(short.MaxValue, eight);
    }

    [Fact]
    public void A_new_tower_chimes_once_rather_than_once_per_blob()
    {
        var world = new PetWorld(TestSkins.Create()) { Sound = _rig.Sound };
        short[] oneChime = SoundRig.Mixed(sound => sound.PlayStackPop(world.MiniBlobCount - 1));

        world.SetFormation(FormationMode.TowerStack);
        _rig.PlayOut();

        Assert.Equal(oneChime, _rig.Output.Written.Skip(SoundRig.LeadInSamples));
    }

    private static int At(short[] samples, int index) => index < samples.Length ? samples[index] : 0;
}
