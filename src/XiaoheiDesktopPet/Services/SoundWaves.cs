namespace XiaoheiDesktopPet.Services;

public static class SoundWaves
{
    public const int SampleRate = 22050;

    private const double BellAttackSamples = 40.0;
    private const double BellRingDecay = 6.0;
    // An overtone that is not a whole multiple is what makes a strike sound like a bell.
    private const double BellOvertoneRatio = 2.76;
    private const double BellOvertoneLevel = 0.25;
    private const double BellOvertoneDecay = 18.0;

    public static short[] Pop(double freq, double durationSec, double volume)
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
        return samples;
    }

    public static short[] Marimba(double freq, double durationSec, double volume)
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
        return samples;
    }

    public static short[] Chirp(double startFreq, double endFreq, double durationSec, double volume)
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
        return samples;
    }

    public static short[] DoubleChirp(double f1, double f2, double durationSec, double volume)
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
        return samples;
    }

    public static short[] Arpeggio(double[] notes, double durationSec, double volume)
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
        return samples;
    }

    // Two bell strikes that ring on, unlike any of the short typing and effect sounds.
    public static short[] Chime(double firstFreq, double secondFreq, double durationSec, double volume)
    {
        const double SecondStrikeSec = 0.16;
        const double FadeOutSec = 0.04;
        int count = (int)(SampleRate * durationSec);
        short[] samples = new short[count];
        for (int i = 0; i < count; i++)
        {
            double t = (double)i / SampleRate;
            double fadeOut = Math.Min(1.0, (durationSec - t) / FadeOutSec);
            double val = (Bell(firstFreq, t) + Bell(secondFreq, t - SecondStrikeSec)) * fadeOut * volume;
            samples[i] = (short)(Math.Clamp(val, -1.0, 1.0) * short.MaxValue);
        }
        return samples;
    }

    private static double Bell(double freq, double t)
    {
        if (t < 0)
        {
            return 0;
        }

        double attack = Math.Min(1.0, t * SampleRate / BellAttackSamples);
        double overtone = BellOvertoneLevel * Math.Sin(2.0 * Math.PI * freq * BellOvertoneRatio * t)
            * Math.Exp(-t * BellOvertoneDecay);
        return (Math.Sin(2.0 * Math.PI * freq * t) + overtone) * Math.Exp(-t * BellRingDecay) * attack;
    }
}
