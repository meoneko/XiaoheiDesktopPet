using System;
using System.Linq;
using System.Threading;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Tests;

// A synthesizer on a fake device, stepped by the test instead of by the audio thread.
internal sealed class SoundRig
{
    private const int MostSteps = 1000;
    public const int LeadInSamples = 2 * AudioPlayer.BlockSamples;

    public FakeAudioOutput Output { get; } = new();
    public FakeTimeProvider Time { get; } = new();
    public AudioPlayer Player { get; }
    public SoundSynthesizer Sound { get; }

    public SoundRig()
    {
        Player = new AudioPlayer(Output, Time);
        Sound = new SoundSynthesizer(Player);
    }

    // Trimmed of the silence around the sound.
    public short[] PlayOut()
    {
        Output.Written.Clear();
        for (int step = 0; step < MostSteps; step++)
        {
            int written = Output.Written.Count;
            Player.Pump();
            Output.FinishBlocks();
            if (Output.Written.Count == written)
            {
                return Trim(Output.Written.ToArray());
            }
        }

        throw new InvalidOperationException("The sound never ended.");
    }

    // The blocks mixed on a freshly opened device, so two results line up sample for sample.
    public static short[] Mixed(Action<SoundSynthesizer> play)
    {
        var rig = new SoundRig();
        play(rig.Sound);
        rig.PlayOut();
        return rig.Output.Written.Skip(LeadInSamples).ToArray();
    }

    public static int Peak(short[] samples) => samples.Length == 0 ? 0 : samples.Max(sample => Math.Abs((int)sample));

    private static short[] Trim(short[] samples)
    {
        int first = Array.FindIndex(samples, sample => sample != 0);
        if (first < 0)
        {
            return Array.Empty<short>();
        }

        int last = Array.FindLastIndex(samples, sample => sample != 0);
        return samples[first..(last + 1)];
    }
}
