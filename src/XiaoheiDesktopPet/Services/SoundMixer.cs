using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

public sealed class SoundMixer
{
    public const int VoiceCount = 8;
    // While an alert sounds, everything else is halved and held near the alert's own level, so it is not drowned.
    private const float GainBesideAlert = 0.5f;
    private const int LimitBesideAlert = short.MaxValue / 5;

    private readonly Voice[] _voices = new Voice[VoiceCount];
    private readonly float[] _gains = { 1f, 1f, 1f };
    private long _startedCount;

    public bool IsPlaying
    {
        get
        {
            foreach (Voice voice in _voices)
            {
                if (voice.Samples != null)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public void SetGain(SoundChannel channel, float gain) => _gains[(int)channel] = gain;

    public void Start(short[] samples, SoundChannel channel)
    {
        int slot = FindVoice();
        if ((slot >= 0) && (_gains[(int)channel] > 0))
        {
            _voices[slot] = new Voice { Samples = samples, Channel = channel, Order = ++_startedCount };
        }
    }

    public void Mix(short[] block)
    {
        bool alertSounds = false;
        foreach (Voice voice in _voices)
        {
            alertSounds |= (voice.Samples != null) && (voice.Channel == SoundChannel.Alerts);
        }

        for (int i = 0; i < block.Length; i++)
        {
            float alerts = 0;
            float others = 0;
            foreach (Voice voice in _voices)
            {
                if ((voice.Samples == null) || (voice.Position + i >= voice.Samples.Length))
                {
                    continue;
                }

                float sample = voice.Samples[voice.Position + i] * _gains[(int)voice.Channel];
                if (voice.Channel == SoundChannel.Alerts)
                {
                    alerts += sample;
                }
                else
                {
                    others += sample;
                }
            }

            if (alertSounds)
            {
                others = Math.Clamp(others * GainBesideAlert, -LimitBesideAlert, LimitBesideAlert);
            }

            block[i] = (short)Math.Clamp(alerts + others, short.MinValue, short.MaxValue);
        }

        Advance(block.Length);
    }

    public void Clear() => Array.Clear(_voices);

    public void ClearAllButAlerts()
    {
        for (int slot = 0; slot < _voices.Length; slot++)
        {
            if (_voices[slot].Channel != SoundChannel.Alerts)
            {
                _voices[slot] = default;
            }
        }
    }

    private void Advance(int samples)
    {
        for (int slot = 0; slot < _voices.Length; slot++)
        {
            _voices[slot].Position += samples;
            if (_voices[slot].Position >= _voices[slot].Samples?.Length)
            {
                _voices[slot] = default;
            }
        }
    }

    // A free voice, else the oldest one that is not an alert. An alert is never cut off.
    private int FindVoice()
    {
        int oldest = -1;
        for (int slot = 0; slot < _voices.Length; slot++)
        {
            if (_voices[slot].Samples == null)
            {
                return slot;
            }

            if ((_voices[slot].Channel != SoundChannel.Alerts)
                && ((oldest < 0) || (_voices[slot].Order < _voices[oldest].Order)))
            {
                oldest = slot;
            }
        }

        return oldest;
    }

    private struct Voice
    {
        public short[]? Samples;
        public SoundChannel Channel;
        public int Position;
        public long Order;
    }
}
