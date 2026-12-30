using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

// What an agent has on screen now. UI thread only, and memory only.
public sealed class CompanionCues
{
    public const double NoteSeconds = 10;
    // A flood neither flickers the note nor keeps the cat bursting.
    public const double MinIntervalSeconds = 2;

    private readonly CompanionMoodPose _mood = new();
    private double _noteShownSeconds = double.NegativeInfinity;
    private double _moodShownSeconds = double.NegativeInfinity;
    private CompanionMood? _playing;

    public CompanionNote? Note { get; private set; }
    public double MoodShownSeconds => _moodShownSeconds;

    public CompanionMood? ActiveMood(double now)
        => now - _moodShownSeconds < CompanionMoodPose.DurationSeconds ? _playing : null;

    public CompanionCueOutcome Show(CompanionCue cue, double now)
    {
        double previous = cue.Note == null ? _moodShownSeconds : _noteShownSeconds;
        if (now - previous < MinIntervalSeconds)
        {
            return CompanionCueOutcome.TooSoon;
        }

        if (cue.Note != null)
        {
            Note = cue.Note;
            _noteShownSeconds = now;
        }
        else if (cue.Mood is CompanionMood mood)
        {
            _mood.Play(mood, now);
            _playing = mood;
            _moodShownSeconds = now;
        }

        return CompanionCueOutcome.Shown;
    }

    public void Step(PetWorld world, double now) => _mood.Step(world, now);

    public void Expire(double now)
    {
        if (now - _noteShownSeconds >= NoteSeconds)
        {
            Note = null;
        }
    }

    // For a pet that is no longer seen: nothing comes back with it. True when a note was taken down.
    public bool Drop()
    {
        bool hadNote = Note != null;
        Note = null;
        _mood.Stop();
        _playing = null;
        return hadNote;
    }
}
