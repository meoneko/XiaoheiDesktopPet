using XiaoheiDesktopPet.World;

namespace XiaoheiDesktopPet.Companion;

// Only the happy face and particles: no state, speed or squash changes, so it cannot make the cat hop or wake, and it
// goes on top of dragging, formations and the typing pose.
public sealed class CompanionMoodPose
{
    public const double DurationSeconds = 6;
    private const double BurstIntervalSeconds = 1.5;
    // Renewed every frame, so the face is gone a moment after the mood is.
    private const double FaceHoldSeconds = 0.1;
    private const double BurstDrop = 4;

    private readonly List<Particle> _spawned = new();
    private CompanionMood _mood;
    private double _endsSeconds;
    private double _nextBurstSeconds;

    public void Play(CompanionMood mood, double now)
    {
        _mood = mood;
        _endsSeconds = now + DurationSeconds;
        _nextBurstSeconds = now;
    }

    public void Stop()
    {
        _endsSeconds = 0;
        foreach (Particle particle in _spawned)
        {
            particle.Life = 0;
        }

        _spawned.Clear();
    }

    public void Step(PetWorld world, double now)
    {
        if (now >= _endsSeconds)
        {
            return;
        }

        PetEntity cat = world.MainCat;
        // The shield's cover pose wins, and a happy face would read as waking the sleeper.
        if (IsCheerful && !world.IsEyeCovered && (cat.State != PetState.Sleeping))
        {
            cat.HappyTimer = Math.Max(cat.HappyTimer, FaceHoldSeconds);
        }

        if (now >= _nextBurstSeconds)
        {
            _nextBurstSeconds = now + BurstIntervalSeconds;
            Burst(world, cat);
        }
    }

    private bool IsCheerful => _mood is CompanionMood.Happy or CompanionMood.Love or CompanionMood.Celebrate;

    private void Burst(PetWorld world, PetEntity cat)
    {
        (ParticleKind kind, int count, Color color) = _mood switch
        {
            CompanionMood.Love => (ParticleKind.Heart, 4, Color.FromRgb(255, 120, 152)),
            CompanionMood.Celebrate => (ParticleKind.HitStar, 8, Color.FromRgb(255, 204, 88)),
            CompanionMood.Sad => (ParticleKind.Tear, 5, Color.FromRgb(96, 165, 232)),
            CompanionMood.Angry => (ParticleKind.AngerMark, 3, Color.FromRgb(226, 70, 60)),
            CompanionMood.Surprised => (ParticleKind.Exclamation, 3, Color.FromRgb(245, 150, 40)),
            CompanionMood.Sleepy => (ParticleKind.SleepZ, 3, Color.FromRgb(140, 150, 220)),
            _ => (ParticleKind.Sparkle, 5, Color.FromRgb(255, 224, 130))
        };

        _spawned.RemoveAll(particle => !particle.IsAlive);
        int first = world.Particles.Count;
        world.SpawnBurst(cat.X, cat.HeadTopY - BurstDrop, kind, count, color);
        for (int index = first; index < world.Particles.Count; index++)
        {
            _spawned.Add(world.Particles[index]);
        }
    }
}
