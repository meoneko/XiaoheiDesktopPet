using System.IO;
using System.Media;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Pure C# zero-dependency procedural WAV synthesizer.
/// Generates soft pops, marimba notes, cat chirps, slingshot boings, and bowling strikes in memory.
/// </summary>
public sealed class SoundSynthesizer
{
    private const int SampleRate = 22050;
    private readonly Random _rng = new();

    private readonly byte[][] _softPopNotes;
    private readonly byte[][] _marimbaNotes;
    private readonly byte[][] _catChirpNotes;

    private readonly byte[] _boingSound;
    private readonly byte[] _launchSound;
    private readonly byte[] _pokeSound;
    private readonly byte[] _recallSound;
    private readonly byte[] _bowlingHitSound;
    private readonly byte[] _strikeSound;
    private readonly byte[][] _stackChimes;

    public SoundTheme Theme { get; set; } = SoundTheme.SoftPop;
    public bool Enabled { get; set; } = true;

    public SoundSynthesizer()
    {
        // Pentatonic scale frequencies for pleasant, never-annoying typing sounds
        double[] scale = { 523.25, 587.33, 659.25, 783.99, 880.00, 1046.50 };

        _softPopNotes = scale.Select(f => GeneratePopWav(f * 0.75, 0.045, 0.22)).ToArray();
        _marimbaNotes = scale.Select(f => GenerateMarimbaWav(f, 0.09, 0.24)).ToArray();
        _catChirpNotes = scale.Select(f => GenerateChirpWav(f * 1.15, f * 1.45, 0.075, 0.20)).ToArray();

        _stackChimes = scale.Select(f => GenerateMarimbaWav(f * 1.25, 0.12, 0.28)).ToArray();
        _boingSound = GenerateChirpWav(220, 440, 0.14, 0.28);
        _launchSound = GenerateChirpWav(190, 740, 0.18, 0.30);
        _pokeSound = GenerateChirpWav(520, 820, 0.09, 0.25);
        _recallSound = GenerateDoubleChirpWav(587.33, 880.0, 0.16, 0.26);
        _bowlingHitSound = GeneratePopWav(340, 0.08, 0.34);
        _strikeSound = GenerateArpeggioWav(new[] { 523.25, 659.25, 783.99, 1046.50 }, 0.38, 0.32);
    }

    public void PlayKeyTap()
    {
        if (!Enabled || Theme == SoundTheme.Muted)
            return;

        byte[][] bank = Theme switch
        {
            SoundTheme.Marimba => _marimbaNotes,
            SoundTheme.CatChirp => _catChirpNotes,
            _ => _softPopNotes
        };

        PlayBuffer(bank[_rng.Next(bank.Length)]);
    }

    public void PlayBounce() => PlayIfEnabled(_boingSound);
    public void PlayLaunch() => PlayIfEnabled(_launchSound);
    public void PlayPoke() => PlayIfEnabled(_pokeSound);
    public void PlayRecall() => PlayIfEnabled(_recallSound);
    public void PlayBowlingHit() => PlayIfEnabled(_bowlingHitSound);
    public void PlayStrike() => PlayIfEnabled(_strikeSound);

    public void PlayStackPop(int index)
    {
        if (!Enabled || Theme == SoundTheme.Muted)
            return;
        PlayBuffer(_stackChimes[Math.Clamp(index, 0, _stackChimes.Length - 1)]);
    }

    private void PlayIfEnabled(byte[] wav)
    {
        if (!Enabled || Theme == SoundTheme.Muted)
            return;
        PlayBuffer(wav);
    }

    private static void PlayBuffer(byte[] wavBytes)
    {
        try
        {
            var ms = new MemoryStream(wavBytes, writable: false);
            using var player = new SoundPlayer(ms);
            player.Play();
        }
        catch
        {
            // Ignore gracefully if no audio endpoint is available.
        }
    }

    private static byte[] GeneratePopWav(double freq, double durationSec, double volume)
    {
        int count = (int)(SampleRate * durationSec);
        short[] samples = new short[count];
        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            double progress = (double)i / count;
            double env = Math.Sin(Math.PI * Math.Min(1.0, progress * 3.0)) * Math.Exp(-progress * 8.0);
            double instantFreq = freq * (1.0 + 0.5 * Math.Exp(-progress * 14.0));
            double val = Math.Sin(2.0 * Math.PI * instantFreq * t) * env * volume;
            samples[i] = (short)(Math.Clamp(val, -1.0, 1.0) * short.MaxValue);
        }
        return WrapAsWav(samples);
    }

    private static byte[] GenerateMarimbaWav(double freq, double durationSec, double volume)
    {
        int count = (int)(SampleRate * durationSec);
        short[] samples = new short[count];
        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            double progress = (double)i / count;
            double env = Math.Min(1.0, i / 40.0) * Math.Exp(-progress * 6.5);
            double val = (Math.Sin(2.0 * Math.PI * freq * t)
                          + 0.35 * Math.Sin(2.0 * Math.PI * freq * 2.0 * t) * Math.Exp(-progress * 12.0))
                         * env * volume * 0.75;
            samples[i] = (short)(Math.Clamp(val, -1.0, 1.0) * short.MaxValue);
        }
        return WrapAsWav(samples);
    }

    private static byte[] GenerateChirpWav(double startFreq, double endFreq, double durationSec, double volume)
    {
        int count = (int)(SampleRate * durationSec);
        short[] samples = new short[count];
        double phase = 0;
        for (int i = 0; i < count; i++)
        {
            double progress = (double)i / count;
            double freq = startFreq + (endFreq - startFreq) * progress;
            phase += 2.0 * Math.PI * freq / SampleRate;
            double env = Math.Sin(Math.PI * progress) * Math.Exp(-progress * 2.2);
            double val = Math.Sin(phase) * env * volume;
            samples[i] = (short)(Math.Clamp(val, -1.0, 1.0) * short.MaxValue);
        }
        return WrapAsWav(samples);
    }

    private static byte[] GenerateDoubleChirpWav(double f1, double f2, double durationSec, double volume)
    {
        int count = (int)(SampleRate * durationSec);
        short[] samples = new short[count];
        double phase = 0;
        for (int i = 0; i < count; i++)
        {
            double progress = (double)i / count;
            bool secondHalf = progress >= 0.48;
            double localP = secondHalf ? (progress - 0.48) / 0.52 : progress / 0.48;
            double freq = secondHalf ? f2 * (0.95 + 0.25 * localP) : f1 * (0.95 + 0.2 * localP);
            phase += 2.0 * Math.PI * freq / SampleRate;
            double env = Math.Sin(Math.PI * Math.Clamp(localP, 0, 1));
            double val = Math.Sin(phase) * env * volume;
            samples[i] = (short)(Math.Clamp(val, -1.0, 1.0) * short.MaxValue);
        }
        return WrapAsWav(samples);
    }

    private static byte[] GenerateArpeggioWav(double[] notes, double durationSec, double volume)
    {
        int count = (int)(SampleRate * durationSec);
        short[] samples = new short[count];
        int stepSamples = count / notes.Length;

        for (int n = 0; n < notes.Length; n++)
        {
            int start = n * stepSamples;
            double freq = notes[n];
            for (int i = start; i < count; i++)
            {
                double t = (double)(i - start) / SampleRate;
                double decay = Math.Exp(-t * 10.0);
                double attack = Math.Min(1.0, (i - start) / 40.0);
                double val = Math.Sin(2.0 * Math.PI * freq * t) * decay * attack * volume * 0.55;
                int mixed = samples[i] + (int)(val * short.MaxValue);
                samples[i] = (short)Math.Clamp(mixed, short.MinValue, short.MaxValue);
            }
        }
        return WrapAsWav(samples);
    }

    private static byte[] WrapAsWav(short[] pcmSamples)
    {
        int dataSize = pcmSamples.Length * sizeof(short);
        using var ms = new MemoryStream(44 + dataSize);
        using var bw = new BinaryWriter(ms);

        bw.Write("RIFF".ToCharArray());
        bw.Write(36 + dataSize);
        bw.Write("WAVE".ToCharArray());
        bw.Write("fmt ".ToCharArray());
        bw.Write(16);               // PCM chunk size
        bw.Write((short)1);         // PCM format
        bw.Write((short)1);         // Mono
        bw.Write(SampleRate);
        bw.Write(SampleRate * 2);   // Byte rate
        bw.Write((short)2);         // Block align
        bw.Write((short)16);        // Bits per sample
        bw.Write("data".ToCharArray());
        bw.Write(dataSize);

        for (int i = 0; i < pcmSamples.Length; i++)
            bw.Write(pcmSamples[i]);

        return ms.ToArray();
    }
}
