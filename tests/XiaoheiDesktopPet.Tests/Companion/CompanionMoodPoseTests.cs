using System;
using System.Linq;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class CompanionMoodPoseTests
{
    private readonly PetWorld _world = TestSkins.World();
    private readonly CompanionMoodPose _mood = new();

    private PetEntity Cat => _world.MainCat;

    public static TheoryData<CompanionMood, PetState> Everywhere()
    {
        var cases = new TheoryData<CompanionMood, PetState>();
        foreach (CompanionMood mood in Enum.GetValues<CompanionMood>())
        {
            foreach (PetState state in Enum.GetValues<PetState>())
            {
                cases.Add(mood, state);
            }
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(Everywhere))]
    public void A_mood_changes_the_face_and_adds_particles_and_nothing_else(CompanionMood mood, PetState state)
    {
        Cat.State = state;
        var before = (Cat.X, Cat.Y, Cat.Vx, Cat.Vy, Cat.State, Cat.ScaleX, Cat.ScaleY, Cat.SurprisedTimer);
        var formation = _world.CurrentFormation;

        _mood.Play(mood, 0);
        _mood.Step(_world, 0);

        Assert.Equal(before, (Cat.X, Cat.Y, Cat.Vx, Cat.Vy, Cat.State, Cat.ScaleX, Cat.ScaleY, Cat.SurprisedTimer));
        Assert.Equal(formation, _world.CurrentFormation);
        Assert.NotEmpty(_world.Particles);
        // A sleeping cat is not given a face that reads as awake.
        bool isCheerful = mood is CompanionMood.Happy or CompanionMood.Love or CompanionMood.Celebrate;
        Assert.Equal(isCheerful && (state != PetState.Sleeping), Cat.HappyTimer > 0);
    }

    [Fact]
    public void Each_mood_has_its_own_particles()
    {
        ParticleKind[] kinds = Enum.GetValues<CompanionMood>().Select(mood =>
        {
            var world = TestSkins.World();
            var pose = new CompanionMoodPose();
            pose.Play(mood, 0);
            pose.Step(world, 0);
            return Assert.Single(world.Particles.Select(particle => particle.Kind).Distinct());
        }).ToArray();

        Assert.Equal(kinds.Length, kinds.Distinct().Count());
    }

    [Fact]
    public void The_privacy_shield_pose_wins_over_a_mood()
    {
        _world.IsEyeCovered = true;

        _mood.Play(CompanionMood.Happy, 0);
        _mood.Step(_world, 0);

        Assert.Equal(0, Cat.HappyTimer);
    }

    [Fact]
    public void A_mood_ends_by_itself()
    {
        _mood.Play(CompanionMood.Love, 0);
        _mood.Step(_world, CompanionMoodPose.DurationSeconds - 0.1);
        Assert.True(Cat.HappyTimer > 0);
        Cat.HappyTimer = 0;
        int particles = _world.Particles.Count;

        _mood.Step(_world, CompanionMoodPose.DurationSeconds);
        _mood.Step(_world, CompanionMoodPose.DurationSeconds + 60);

        Assert.Equal(0, Cat.HappyTimer);
        Assert.Equal(particles, _world.Particles.Count);
    }

    [Fact]
    public void Stopped_it_takes_its_particles_with_it_and_leaves_the_others()
    {
        _world.SpawnBurst(10, 10, ParticleKind.Sparkle, 2, System.Windows.Media.Colors.White);
        _mood.Play(CompanionMood.Celebrate, 0);
        _mood.Step(_world, 0);

        _mood.Stop();
        _world.Step(0.01);

        Assert.Equal(2, _world.Particles.Count);
        _mood.Step(_world, 0.1);
        Assert.Equal(2, _world.Particles.Count);
    }
}
