using XiaoheiDesktopPet.Audio;

namespace XiaoheiDesktopPet.Companion;

public sealed class CompanionChimes
{
    // Parallel tool calls and subagents move a session between waiting and coding many times a minute.
    public const double RepeatQuietSeconds = 20;
    // Longer than the chime, so sessions changing at once are heard as one.
    private const double OverlapQuietSeconds = 1;

    private readonly SoundSynthesizer _sound;
    private readonly Func<bool> _ringsWhenFinished;
    private readonly Dictionary<(string, string, CompanionState), double> _rung = new();
    private double _lastChimeSeconds = double.NegativeInfinity;

    public CompanionChimes(SoundSynthesizer sound, Func<bool> ringsWhenFinished)
    {
        _sound = sound;
        _ringsWhenFinished = ringsWhenFinished;
    }

    public void Hear(CompanionSession entered)
    {
        bool isSwitchedOff = (entered.State != CompanionState.WaitingApproval) && !_ringsWhenFinished();
        if (!entered.CallsForUser || isSwitchedOff)
        {
            return;
        }

        double now = entered.EnteredSeconds;
        Forget(now);
        if (!_rung.TryAdd((entered.Source, entered.SessionId, entered.State), now))
        {
            return;
        }

        if ((now - _lastChimeSeconds) >= OverlapQuietSeconds)
        {
            _lastChimeSeconds = now;
            _sound.PlayAlert();
        }
    }

    private void Forget(double now)
    {
        foreach (((string, string, CompanionState) key, double rungSeconds) in _rung)
        {
            if ((now - rungSeconds) >= RepeatQuietSeconds)
            {
                _rung.Remove(key);
            }
        }
    }
}
