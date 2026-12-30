using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;

namespace XiaoheiDesktopPet.Audio;

// Without a player it is silent.
public sealed class SoundSynthesizer : IDisposable
{
    private readonly AudioPlayer? _player;
    private readonly Random _rng = new();

    private readonly short[][] _softPopNotes;
    private readonly short[][] _marimbaNotes;
    private readonly short[][] _catChirpNotes;

    private readonly short[] _boingSound;
    private readonly short[] _launchSound;
    private readonly short[] _pokeSound;
    private readonly short[] _recallSound;
    private readonly short[] _bowlingHitSound;
    private readonly short[] _strikeSound;
    private readonly short[][] _stackChimes;
    private readonly short[] _alertSound;

    public SoundTheme Theme { get; private set; } = SoundTheme.SoftPop;

    public SoundSynthesizer(AudioPlayer? player = null)
    {
        _player = player;

        // Pentatonic scale frequencies for pleasant, never-annoying typing sounds
        double[] scale = { 523.25, 587.33, 659.25, 783.99, 880.00, 1046.50 };

        _softPopNotes = scale.Select(f => SoundWaves.Pop(f * 0.75, 0.045, 0.22)).ToArray();
        _marimbaNotes = scale.Select(f => SoundWaves.Marimba(f, 0.09, 0.24)).ToArray();
        _catChirpNotes = scale.Select(f => SoundWaves.Chirp(f * 1.15, f * 1.45, 0.075, 0.20)).ToArray();

        _stackChimes = scale.Select(f => SoundWaves.Marimba(f * 1.25, 0.12, 0.28)).ToArray();
        _boingSound = SoundWaves.Chirp(220, 440, 0.14, 0.28);
        _launchSound = SoundWaves.Chirp(190, 740, 0.18, 0.30);
        _pokeSound = SoundWaves.Chirp(520, 820, 0.09, 0.25);
        _recallSound = SoundWaves.DoubleChirp(587.33, 880.0, 0.16, 0.26);
        _bowlingHitSound = SoundWaves.Pop(340, 0.08, 0.34);
        _strikeSound = SoundWaves.Arpeggio(new[] { 523.25, 659.25, 783.99, 1046.50 }, 0.38, 0.32);
        _alertSound = SoundWaves.Chime(1318.51, 1760.00, 0.7, 0.2);
    }

    public void Apply(PetSettings settings)
    {
        Theme = settings.SoundTheme;
        _player?.SetGain(SoundChannel.Typing, settings.TypingSound.Gain);
        _player?.SetGain(SoundChannel.Effects, settings.EffectsSound.Gain);
        _player?.SetGain(SoundChannel.Alerts, settings.AlertSound.Gain);
    }

    public void PlayKeyTap()
    {
        short[][] bank = Theme switch
        {
            SoundTheme.Marimba => _marimbaNotes,
            SoundTheme.CatChirp => _catChirpNotes,
            _ => _softPopNotes
        };

        _player?.Play(bank[_rng.Next(bank.Length)], SoundChannel.Typing);
    }

    public void PlayBounce() => PlayEffect(_boingSound);
    public void PlayLaunch() => PlayEffect(_launchSound);
    public void PlayPoke() => PlayEffect(_pokeSound);
    public void PlayRecall() => PlayEffect(_recallSound);
    public void PlayBowlingHit() => PlayEffect(_bowlingHitSound);
    public void PlayStrike() => PlayEffect(_strikeSound);
    public void PlayStackPop(int index) => PlayEffect(_stackChimes[Math.Clamp(index, 0, _stackChimes.Length - 1)]);
    public void PlayAlert() => _player?.Play(_alertSound, SoundChannel.Alerts);

    public void Dispose() => _player?.Dispose();

    private void PlayEffect(short[] samples) => _player?.Play(samples, SoundChannel.Effects);
}
