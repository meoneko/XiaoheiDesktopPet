using System;
using System.Collections.Generic;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Headless tests for the 60fps LivePreviewEngine and LivePreviewRenderer covering
/// cursor-driven eye tracking, blinking, ear twitch, tail sway, walk-sheet playback
/// (painted vs live-eye), state switching, and dark/light backdrop rendering.
/// </summary>
public sealed class LivePreviewEngineTests
{
    [Fact]
    public void Step_advances_cursor_driven_eye_offset_blink_ear_twitch_and_tail_sway()
    {
        var engine = new LivePreviewEngine();
        engine.SetState(PreviewAnimationState.Idle);
        engine.SetSimulatedCursor(0.95f, 0.20f);

        LivePreviewFramePose first = engine.Step(1.0 / 60.0);
        Assert.True(first.EyeOffsetX > 0.5f, "Looking right should produce positive EyeOffsetX.");
        Assert.True(first.EyeOffsetY < -0.3f, "Looking up should produce negative EyeOffsetY.");

        // Step through 4 seconds at 60fps and verify blink, ear twitch, and tail sway all activate.
        bool sawBlink = false;
        bool sawEarTwitch = false;
        float minTail = float.MaxValue;
        float maxTail = float.MinValue;

        for (int frame = 0; frame < 240; frame++)
        {
            LivePreviewFramePose pose = engine.Step(1.0 / 60.0);
            if (pose.BlinkProgress > 0.5f)
            {
                sawBlink = true;
            }

            if ((Math.Abs(pose.LeftEarTwitchDegrees) > 1.0f) || (Math.Abs(pose.RightEarTwitchDegrees) > 1.0f))
            {
                sawEarTwitch = true;
            }

            minTail = Math.Min(minTail, pose.TailWagDegrees);
            maxTail = Math.Max(maxTail, pose.TailWagDegrees);
        }

        Assert.True(sawBlink, "Expected at least one natural blink within 4 seconds.");
        Assert.True(sawEarTwitch, "Expected at least one ear twitch within 4 seconds.");
        Assert.True((maxTail - minTail) > 8.0f, "Expected fluid tail wag range.");
    }

    [Fact]
    public void Walk_state_advances_frames_and_resolves_frame_eyes_only_when_eye_tracking_enabled()
    {
        var frameEyes = new List<WalkFrameEyeSocket>
        {
            new() { LeftX = 0.30, LeftY = 0.35, RightX = 0.60, RightY = 0.35, Rx = 0.06, Ry = 0.06 },
            new() { LeftX = 0.32, LeftY = 0.36, RightX = 0.62, RightY = 0.36, Rx = 0.06, Ry = 0.06 },
            new() { LeftX = 0.34, LeftY = 0.37, RightX = 0.64, RightY = 0.37, Rx = 0.06, Ry = 0.06 },
            new() { LeftX = 0.31, LeftY = 0.35, RightX = 0.61, RightY = 0.35, Rx = 0.06, Ry = 0.06 }
        };

        var liveEyeWalk = new WalkSheetConfig
        {
            FrameCount = 4,
            Fps = 10,
            FrameWidth = 100,
            FrameHeight = 100,
            EyeTrackingInWalk = true,
            FrameEyes = frameEyes
        };

        var paintedEyeWalk = new WalkSheetConfig
        {
            FrameCount = 4,
            Fps = 10,
            FrameWidth = 100,
            FrameHeight = 100,
            EyeTrackingInWalk = false,
            FrameEyes = Array.Empty<WalkFrameEyeSocket>()
        };

        var engine = new LivePreviewEngine();
        engine.SetState(PreviewAnimationState.Walk);

        // At t = 0.15s with 10fps -> frame index 1.
        LivePreviewFramePose livePose = engine.Step(0.15, liveEyeWalk);
        Assert.Equal(1, livePose.WalkFrameIndex);
        Assert.NotNull(livePose.ActiveWalkEyeSocket);
        Assert.Equal(0.32, livePose.ActiveWalkEyeSocket!.LeftX, precision: 3);

        // Painted-eye walk sheet must not emit live eye socket overlay.
        LivePreviewFramePose paintedPose = engine.Step(0.10, paintedEyeWalk);
        Assert.Equal(2, paintedPose.WalkFrameIndex);
        Assert.Null(paintedPose.ActiveWalkEyeSocket);
    }

    [Fact]
    public void State_switcher_supports_all_states_and_sleep_closes_eyelids_while_happy_boosts_blush()
    {
        var engine = new LivePreviewEngine();

        engine.SetState(PreviewAnimationState.Sleep);
        LivePreviewFramePose sleepPose = engine.Step(1.0 / 60.0);
        Assert.Equal(PreviewAnimationState.Sleep, sleepPose.State);
        Assert.Equal(1.0f, sleepPose.BlinkProgress);

        engine.SetState(PreviewAnimationState.Happy);
        LivePreviewFramePose happyPose = engine.Step(1.0 / 60.0);
        Assert.Equal(PreviewAnimationState.Happy, happyPose.State);
        Assert.True(happyPose.BlushIntensity > 0.7f);

        engine.SetState(PreviewAnimationState.Fly);
        Assert.Equal(PreviewAnimationState.Fly, engine.Step(1.0 / 60.0).State);

        engine.SetState(PreviewAnimationState.MiniCompanion);
        Assert.Equal(PreviewAnimationState.MiniCompanion, engine.Step(1.0 / 60.0).State);
    }

    [Fact]
    public void Backdrop_toggle_and_auto_orbit_update_theme_and_cursor_position()
    {
        var engine = new LivePreviewEngine();
        engine.SetBackdrop(PreviewBackdropTheme.Light);
        engine.AutoOrbitCursor = true;

        LivePreviewFramePose poseA = engine.Step(0.25);
        LivePreviewFramePose poseB = engine.Step(0.50);

        Assert.Equal(PreviewBackdropTheme.Light, poseB.Backdrop);
        Assert.NotEqual(poseA.SimulatedCursorNormalizedX, poseB.SimulatedCursorNormalizedX);
    }

    [Fact]
    public void Renderer_renders_all_states_with_distinct_dark_and_light_backdrops()
    {
        var engine = new LivePreviewEngine();
        var renderer = new LivePreviewRenderer();
        var rig = new CharacterRigConfig();

        using var idleSprite = CreateTestSprite(120, 120, new SKColor(40, 38, 48, 255));
        using var walkStrip = CreateTestSprite(400, 100, new SKColor(60, 80, 120, 255));
        var walkConfig = new WalkSheetConfig
        {
            FrameCount = 4,
            Fps = 12,
            FrameWidth = 100,
            FrameHeight = 100,
            EyeTrackingInWalk = true,
            FrameEyes = new[]
            {
                new WalkFrameEyeSocket { LeftX = 0.3, LeftY = 0.4, RightX = 0.7, RightY = 0.4, Rx = 0.06, Ry = 0.06 }
            }
        };

        var assets = new LivePreviewAssetSet
        {
            IdleFallback = idleSprite,
            WalkSheetBitmap = walkStrip,
            WalkSheetConfig = walkConfig,
            MiniBase = idleSprite
        };

        SKColor darkCorner = RenderAndSampleCorner(engine, renderer, rig, assets, PreviewBackdropTheme.Dark);
        SKColor lightCorner = RenderAndSampleCorner(engine, renderer, rig, assets, PreviewBackdropTheme.Light);

        Assert.True(darkCorner.Red < 60, $"Expected dark backdrop corner, got {darkCorner}");
        Assert.True(lightCorner.Red > 200, $"Expected light backdrop corner, got {lightCorner}");
    }

    private static SKColor RenderAndSampleCorner(
        LivePreviewEngine engine,
        LivePreviewRenderer renderer,
        CharacterRigConfig rig,
        LivePreviewAssetSet assets,
        PreviewBackdropTheme theme)
    {
        var info = new SKImageInfo(320, 240, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);

        engine.SetBackdrop(theme);
        foreach (PreviewAnimationState state in Enum.GetValues<PreviewAnimationState>())
        {
            engine.SetState(state);
            LivePreviewFramePose pose = engine.Step(1.0 / 60.0, assets.WalkSheetConfig);
            renderer.Render(surface.Canvas, info.Width, info.Height, pose, rig, assets);
        }

        using SKImage snapshot = surface.Snapshot();
        using SKBitmap readback = SKBitmap.FromImage(snapshot);
        return readback.GetPixel(4, 4);
    }

    private static SKBitmap CreateTestSprite(int width, int height, SKColor fill)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var paint = new SKPaint { Color = fill, Style = SKPaintStyle.Fill };
        canvas.DrawOval(new SKRect(10, 10, width - 10, height - 10), paint);
        return bitmap;
    }
}
