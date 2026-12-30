using System;
using System.IO;
using System.Windows.Media.Imaging;
using XiaoheiDesktopPet.Contracts;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

/// <summary>
/// Headless runtime tests for Issue 05: scale-invariant Root-Motion Hybrid playback,
/// cadence clamping, physics/render walk-tilt separation, and smooth start/stop/turn transitions.
/// </summary>
public sealed class TaskbarRootMotionHybridTests : IDisposable
{
    private readonly string _tempRoot;

    public TaskbarRootMotionHybridTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "xiaohei-issue05-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }
        catch
        {
            // Ignore temp cleanup errors.
        }
    }

    [Fact]
    public void Foot_to_ground_travel_per_cycle_is_locked_across_resolutions_sizes_and_megamerge_scale()
    {
        var lowResConfig = new WalkSheetConfig
        {
            FrameCount = 12,
            Fps = 12,
            FrameWidth = 220,
            FrameHeight = 180,
            StrideWidthRatio = 0.50
        };

        var highResConfig = new WalkSheetConfig
        {
            FrameCount = 24,
            Fps = 24,
            FrameWidth = 440,
            FrameHeight = 360,
            StrideWidthRatio = 0.50
        };

        double speedLowRes = WalkSheetPlayback.ComputeNaturalWalkSpeed(lowResConfig, baseRadius: 38.0, visualScale: 1.0);
        double speedHighRes = WalkSheetPlayback.ComputeNaturalWalkSpeed(highResConfig, baseRadius: 38.0, visualScale: 1.0);
        double speedMegaMerged = WalkSheetPlayback.ComputeNaturalWalkSpeed(lowResConfig, baseRadius: 38.0, visualScale: 1.62);

        // Same physical cycle duration (1.0s) and same aspect ratio => identical natural speed
        Assert.Equal(speedLowRes, speedHighRes, precision: 6);
        // MegaMerge scales natural speed proportionally to VisualScale
        Assert.Equal(speedLowRes * 1.62, speedMegaMerged, precision: 6);

        // Advancing by 1 second at natural speed completes exactly 1.0 cycle at every scale and resolution
        double progressLow = WalkSheetPlayback.AdvanceCycleProgress(
            currentProgress: 0.0,
            distanceMoved: speedLowRes * 1.0,
            lowResConfig,
            baseRadius: 38.0,
            visualScale: 1.0,
            dt: 1.0);

        double progressHigh = WalkSheetPlayback.AdvanceCycleProgress(
            currentProgress: 0.0,
            distanceMoved: speedHighRes * 1.0,
            highResConfig,
            baseRadius: 38.0,
            visualScale: 1.0,
            dt: 1.0);

        double progressMega = WalkSheetPlayback.AdvanceCycleProgress(
            currentProgress: 0.0,
            distanceMoved: speedMegaMerged * 1.0,
            lowResConfig,
            baseRadius: 38.0,
            visualScale: 1.62,
            dt: 1.0);

        Assert.Equal(1.0, progressLow, precision: 6);
        Assert.Equal(1.0, progressHigh, precision: 6);
        Assert.Equal(1.0, progressMega, precision: 6);
    }

    [Fact]
    public void Cycle_progress_cadence_is_clamped_between_0_6x_and_1_6x_fps()
    {
        var config = new WalkSheetConfig
        {
            FrameCount = 10,
            Fps = 10,
            FrameWidth = 200,
            FrameHeight = 200,
            StrideWidthRatio = 0.50
        };

        double naturalSpeed = WalkSheetPlayback.ComputeNaturalWalkSpeed(config, baseRadius: 38.0, visualScale: 1.0);
        double dt = 0.5; // At 10 fps, nominal is 5 frames; clamped range is [3, 8] frames => [0.3, 0.8] cycles.

        double slowProgress = WalkSheetPlayback.AdvanceCycleProgress(
            0.0,
            distanceMoved: naturalSpeed * 0.1 * dt,
            config,
            baseRadius: 38.0,
            visualScale: 1.0,
            dt);

        double fastProgress = WalkSheetPlayback.AdvanceCycleProgress(
            0.0,
            distanceMoved: naturalSpeed * 4.0 * dt,
            config,
            baseRadius: 38.0,
            visualScale: 1.0,
            dt);

        double stationaryProgress = WalkSheetPlayback.AdvanceCycleProgress(
            0.25,
            distanceMoved: 0.0,
            config,
            baseRadius: 38.0,
            visualScale: 1.0,
            dt);

        Assert.Equal(0.3, slowProgress, precision: 6);
        Assert.Equal(0.8, fastProgress, precision: 6);
        Assert.Equal(0.25, stationaryProgress, precision: 6);
    }

    [Fact]
    public void Physics_rotation_stays_zero_during_walking_while_render_tilt_respects_pack_type()
    {
        var walkConfig = new WalkSheetConfig
        {
            FrameCount = 12,
            Fps = 12,
            FrameWidth = 220,
            FrameHeight = 180,
            StrideWidthRatio = 0.45,
            WalkTiltDegrees = 0.0
        };

        var controller = new TaskbarWalkController(new Random(42));
        var pet = new PetEntity
        {
            Id = 1,
            Kind = PetKind.MainCat,
            BaseRadius = 38.0,
            X = 500.0,
            Y = 600.0
        };

        controller.BeginWalk(pet, stageWidth: 1280.0, walkConfig);
        for (int i = 0; i < 30; i++)
        {
            controller.UpdateAutonomousTaskbarPet(
                pet,
                dt: 1.0 / 60.0,
                stageWidth: 1280.0,
                getFloorYAt: _ => 600.0,
                walkConfig,
                _ => { });
        }

        // Physics rotation is never polluted by decorative walk-rocking tilt.
        Assert.Equal(0.0, pet.RotationDeg, precision: 6);
        Assert.True(pet.WalkDistance > 0.0);

        // Vector skin (pack == null) preserves 4.5-degree decorative render tilt.
        pet.WalkPhase = Math.PI * 0.5;
        double vectorTilt = WalkSheetPlayback.ComputeRenderWalkTiltDegrees(pet, pack: null);
        Assert.Equal(4.5, vectorTilt, precision: 4);

        // Baked walk sheet defaults to 0-degree render tilt.
        string packDir = Path.Combine(_tempRoot, "baked");
        TestPngFactory.WriteSolidPng(Path.Combine(packDir, "main_idle.png"), 64, 64);
        TestPngFactory.WriteSolidPng(Path.Combine(packDir, "walk_sheet.png"), 400, 100);
        File.WriteAllText(
            Path.Combine(packDir, "anim.json"),
            CharacterPackJsonSerializer.SerializeAnimation(new CharacterAnimationConfig
            {
                CharacterId = "baked",
                DisplayName = "Baked Cat",
                WalkSheet = new WalkSheetConfig
                {
                    File = "walk_sheet.png",
                    FrameCount = 4,
                    Fps = 12,
                    FrameWidth = 100,
                    FrameHeight = 100,
                    StrideWidthRatio = 0.45,
                    WalkTiltDegrees = 0.0
                }
            }));

        using var manager = new CharacterPackManager(_tempRoot);
        CharacterSpritePack? bakedPack = manager.GetPack("baked");
        Assert.NotNull(bakedPack);

        double bakedTilt = WalkSheetPlayback.ComputeRenderWalkTiltDegrees(pet, bakedPack);
        Assert.Equal(0.0, bakedTilt, precision: 6);

        // Legacy walk sheet pack omitting walkTiltDegrees (null) preserves 4.5-degree fallback.
        string legacyDir = Path.Combine(_tempRoot, "legacy_walk");
        TestPngFactory.WriteSolidPng(Path.Combine(legacyDir, "main_idle.png"), 64, 64);
        TestPngFactory.WriteSolidPng(Path.Combine(legacyDir, "walk_sheet.png"), 400, 100);
        File.WriteAllText(
            Path.Combine(legacyDir, "anim.json"),
            CharacterPackJsonSerializer.SerializeAnimation(new CharacterAnimationConfig
            {
                CharacterId = "legacy_walk",
                DisplayName = "Legacy Walk Cat",
                WalkSheet = new WalkSheetConfig
                {
                    File = "walk_sheet.png",
                    FrameCount = 4,
                    Fps = 12,
                    FrameWidth = 100,
                    FrameHeight = 100,
                    WalkTiltDegrees = null
                }
            }));

        CharacterSpritePack? legacyPack = manager.GetPack("legacy_walk");
        Assert.NotNull(legacyPack);
        double legacyTilt = WalkSheetPlayback.ComputeRenderWalkTiltDegrees(pet, legacyPack);
        Assert.Equal(WalkSheetPlayback.DefaultLegacyWalkTiltDegrees, legacyTilt, precision: 4);
    }

    [Fact]
    public void Start_stop_and_edge_turn_transitions_ease_velocity_reset_contact_frame_and_squash()
    {
        var walkConfig = new WalkSheetConfig
        {
            FrameCount = 12,
            Fps = 12,
            FrameWidth = 220,
            FrameHeight = 180,
            StrideWidthRatio = 0.45,
            WalkTiltDegrees = 0.0
        };

        var controller = new TaskbarWalkController(new Random(7));
        var pet = new PetEntity
        {
            Id = 1,
            Kind = PetKind.MainCat,
            BaseRadius = 38.0,
            X = 640.0,
            Y = 600.0,
            WalkCycleProgress = 0.73,
            WalkPhase = 4.2
        };

        // 1. Start: resets to contact frame 0, triggers squash, eases velocity over ~0.18s
        controller.BeginWalk(pet, stageWidth: 1280.0, walkConfig);
        Assert.Equal(PetState.Walking, pet.State);
        Assert.Equal(0.0, pet.WalkCycleProgress);
        Assert.Equal(0.0, pet.WalkPhase);
        Assert.Equal(WalkTransitionKind.Starting, pet.WalkTransitionKind);
        Assert.NotEqual(1.0, pet.ScaleX);

        double dt = 1.0 / 60.0;
        for (int i = 0; i < 15; i++)
        {
            controller.UpdateAutonomousTaskbarPet(pet, dt, 1280.0, _ => 600.0, walkConfig, _ => { });
        }

        Assert.Equal(WalkTransitionKind.None, pet.WalkTransitionKind);
        Assert.Equal(pet.TargetWalkVx, pet.Vx, precision: 4);

        // 2. Edge turn: approaching right edge initiates smooth turn instead of instant flip
        pet.Facing = 1.0;
        pet.TargetWalkVx = Math.Abs(pet.TargetWalkVx);
        pet.Vx = pet.TargetWalkVx;
        pet.X = 1280.0 - pet.CollisionRadius - 10.0;

        controller.UpdateAutonomousTaskbarPet(pet, dt, 1280.0, _ => 600.0, walkConfig, _ => { });
        Assert.Equal(WalkTransitionKind.Turning, pet.WalkTransitionKind);
        Assert.True(pet.TargetWalkVx < 0.0);
        Assert.NotEqual(1.0, pet.ScaleX);

        for (int i = 0; i < 16; i++)
        {
            controller.UpdateAutonomousTaskbarPet(pet, dt, 1280.0, _ => 600.0, walkConfig, _ => { });
        }

        Assert.Equal(WalkTransitionKind.None, pet.WalkTransitionKind);
        Assert.Equal(-1.0, pet.Facing);
        Assert.True(pet.Vx < 0.0);

        // 3. Stop: when StateTimer elapses, eases to 0 before entering Idle
        pet.StateTimer = 0.005;
        controller.UpdateAutonomousTaskbarPet(pet, dt, 1280.0, _ => 600.0, walkConfig, _ => { });
        Assert.Equal(PetState.Walking, pet.State);
        Assert.Equal(WalkTransitionKind.Stopping, pet.WalkTransitionKind);
        Assert.Equal(0.0, pet.TargetWalkVx);

        for (int i = 0; i < 15; i++)
        {
            controller.UpdateAutonomousTaskbarPet(pet, dt, 1280.0, _ => 600.0, walkConfig, _ => { });
        }

        Assert.Equal(PetState.Idle, pet.State);
        Assert.Equal(0.0, pet.Vx, precision: 6);
        Assert.Equal(WalkTransitionKind.None, pet.WalkTransitionKind);
    }

    [Fact]
    public void Legacy_pack_without_stride_width_ratio_falls_back_cleanly_and_pet_world_steps_root_motion()
    {
        var legacyConfig = new WalkSheetConfig
        {
            FrameCount = 8,
            Fps = 12,
            FrameWidth = 200,
            FrameHeight = 180,
            StrideWidthRatio = null,
            WalkTiltDegrees = null
        };

        Assert.Equal(0.0, WalkSheetPlayback.ComputeNaturalWalkSpeed(legacyConfig, baseRadius: 38.0, visualScale: 1.0));

        var controller = new TaskbarWalkController(new Random(11));
        var legacyPet = new PetEntity
        {
            Id = 1,
            Kind = PetKind.MainCat,
            BaseRadius = 38.0,
            X = 500.0,
            Y = 600.0
        };

        controller.BeginWalk(legacyPet, stageWidth: 1280.0, legacyConfig);
        Assert.InRange(Math.Abs(legacyPet.TargetWalkVx), 58.0, 93.0);

        for (int i = 0; i < 20; i++)
        {
            controller.UpdateAutonomousTaskbarPet(legacyPet, 1.0 / 60.0, 1280.0, _ => 600.0, legacyConfig, _ => { });
        }

        Assert.True(legacyPet.WalkDistance > 0.0);
        Assert.Equal(0.0, legacyPet.WalkCycleProgress);
        Assert.True(legacyPet.WalkPhase > 0.0);
        Assert.Equal(0.0, legacyPet.RotationDeg, precision: 6);

        // PetWorld integration with injected WalkSheetConfig
        var world = new PetWorld();
        world.SetWalkSheetConfigProvider(_ => new WalkSheetConfig
        {
            FrameCount = 12,
            Fps = 12,
            FrameWidth = 220,
            FrameHeight = 180,
            StrideWidthRatio = 0.48,
            WalkTiltDegrees = 0.0
        });

        world.MainCat.State = PetState.Walking;
        world.MainCat.TargetWalkVx = 60.0;
        world.MainCat.Vx = 60.0;
        world.MainCat.StateTimer = 2.0;

        for (int i = 0; i < 20; i++)
        {
            world.Step(1.0 / 60.0);
        }

        Assert.True(world.MainCat.WalkDistance > 0.0);
        Assert.True(world.MainCat.WalkCycleProgress > 0.0);
        Assert.Equal(0.0, world.MainCat.RotationDeg, precision: 6);
    }
}
