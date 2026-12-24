using System;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Deterministic, headless 60fps preview simulation engine. Computes live eye tracking,
/// blinking, head tilt, ear twitch, tail wag, and baked walk-sheet frame progression.
/// </summary>
public sealed class LivePreviewEngine
{
    private const double BlinkIntervalSeconds = 3.2;
    private const double BlinkDurationSeconds = 0.16;
    private const double LeftEarTwitchPeriodSeconds = 2.7;
    private const double RightEarTwitchPeriodSeconds = 3.9;
    private const double EarTwitchWindowSeconds = 0.22;
    private const double OrbitAngularSpeed = 1.4;
    private const float OrbitRadiusX = 0.34f;
    private const float OrbitRadiusY = 0.26f;

    private double _elapsedSeconds;

    public PreviewAnimationState State { get; private set; } = PreviewAnimationState.Idle;
    public PreviewBackdropTheme Backdrop { get; private set; } = PreviewBackdropTheme.Dark;
    public bool AutoOrbitCursor { get; set; }
    public float SimulatedCursorX { get; private set; } = 0.5f;
    public float SimulatedCursorY { get; private set; } = 0.5f;
    public LivePreviewFramePose CurrentPose { get; private set; } = new();

    public void SetState(PreviewAnimationState state)
    {
        State = state;
    }

    public void SetBackdrop(PreviewBackdropTheme backdrop)
    {
        Backdrop = backdrop;
    }

    public void SetSimulatedCursor(float normalizedX, float normalizedY)
    {
        SimulatedCursorX = Math.Clamp(normalizedX, 0f, 1f);
        SimulatedCursorY = Math.Clamp(normalizedY, 0f, 1f);
    }

    public LivePreviewFramePose Step(double deltaSeconds, WalkSheetConfig? walkSheet = null)
    {
        if ((deltaSeconds > 0.0) && !double.IsNaN(deltaSeconds) && !double.IsInfinity(deltaSeconds))
        {
            _elapsedSeconds += Math.Min(deltaSeconds, 0.25);
        }

        if (AutoOrbitCursor)
        {
            double angle = _elapsedSeconds * OrbitAngularSpeed;
            SimulatedCursorX = Math.Clamp(0.5f + ((float)Math.Cos(angle) * OrbitRadiusX), 0.05f, 0.95f);
            SimulatedCursorY = Math.Clamp(0.5f + ((float)Math.Sin(angle * 0.85) * OrbitRadiusY), 0.05f, 0.95f);
        }

        float eyeOffsetX = Math.Clamp((SimulatedCursorX - 0.5f) * 2.0f, -1f, 1f);
        float eyeOffsetY = Math.Clamp((SimulatedCursorY - 0.5f) * 2.0f, -1f, 1f);
        if (State == PreviewAnimationState.Sleep)
        {
            eyeOffsetX = 0f;
            eyeOffsetY = 0f;
        }

        float blinkProgress = ComputeBlinkProgress(_elapsedSeconds, State);
        float bodyBobY = ComputeBodyBobY(_elapsedSeconds, State);
        float headTilt = ComputeHeadTilt(_elapsedSeconds, State, eyeOffsetX);
        float leftEarTwitch = ComputeEarTwitch(_elapsedSeconds, LeftEarTwitchPeriodSeconds, 0.4, State);
        float rightEarTwitch = ComputeEarTwitch(_elapsedSeconds, RightEarTwitchPeriodSeconds, 1.3, State);
        float tailWag = ComputeTailWag(_elapsedSeconds, State);
        float blushIntensity = (State == PreviewAnimationState.Happy) ? 0.92f : 0.35f;

        int walkFrameIndex = ResolveWalkFrameIndex(_elapsedSeconds, State, walkSheet);
        WalkFrameEyeSocket? activeWalkEye = ResolveWalkEyeSocket(State, walkSheet, walkFrameIndex);

        CurrentPose = new LivePreviewFramePose
        {
            State = State,
            Backdrop = Backdrop,
            ElapsedSeconds = _elapsedSeconds,
            BodyBobY = bodyBobY,
            HeadTiltDegrees = headTilt,
            LeftEarTwitchDegrees = leftEarTwitch,
            RightEarTwitchDegrees = rightEarTwitch,
            TailWagDegrees = tailWag,
            EyeOffsetX = eyeOffsetX,
            EyeOffsetY = eyeOffsetY,
            BlinkProgress = blinkProgress,
            BlushIntensity = blushIntensity,
            WalkFrameIndex = walkFrameIndex,
            ActiveWalkEyeSocket = activeWalkEye,
            SimulatedCursorNormalizedX = SimulatedCursorX,
            SimulatedCursorNormalizedY = SimulatedCursorY
        };

        return CurrentPose;
    }

    private static float ComputeBlinkProgress(double elapsed, PreviewAnimationState state)
    {
        if (state == PreviewAnimationState.Sleep)
        {
            return 1.0f;
        }

        double cyclePos = elapsed % BlinkIntervalSeconds;
        if (cyclePos >= BlinkDurationSeconds)
        {
            return 0f;
        }

        double phase = cyclePos / BlinkDurationSeconds;
        return (float)Math.Sin(phase * Math.PI);
    }

    private static float ComputeBodyBobY(double elapsed, PreviewAnimationState state)
    {
        return state switch
        {
            PreviewAnimationState.Happy => (float)(Math.Abs(Math.Sin(elapsed * 6.0)) * -0.045),
            PreviewAnimationState.Fly => (float)(Math.Sin(elapsed * 4.5) * 0.035),
            PreviewAnimationState.Sleep => (float)(Math.Sin(elapsed * 1.6) * 0.008),
            _ => (float)(Math.Sin(elapsed * 2.4) * 0.012)
        };
    }

    private static float ComputeHeadTilt(double elapsed, PreviewAnimationState state, float eyeOffsetX)
    {
        if (state == PreviewAnimationState.Sleep)
        {
            return 0f;
        }

        float sway = (float)(Math.Sin(elapsed * 1.8) * 2.0);
        float happyBoost = (state == PreviewAnimationState.Happy) ? (float)(Math.Sin(elapsed * 5.2) * 5.5) : 0f;
        return (eyeOffsetX * 7.5f) + sway + happyBoost;
    }

    private static float ComputeEarTwitch(
        double elapsed,
        double period,
        double offsetSeconds,
        PreviewAnimationState state)
    {
        if (state == PreviewAnimationState.Sleep)
        {
            return 0f;
        }

        double cycle = (elapsed + offsetSeconds) % period;
        if (cycle >= EarTwitchWindowSeconds)
        {
            return 0f;
        }

        double phase = cycle / EarTwitchWindowSeconds;
        float amplitude = (state == PreviewAnimationState.Happy) ? 14f : 9f;
        return (float)(Math.Sin(phase * Math.PI * 2.0) * amplitude);
    }

    private static float ComputeTailWag(double elapsed, PreviewAnimationState state)
    {
        if (state == PreviewAnimationState.Sleep)
        {
            return (float)(Math.Sin(elapsed * 1.2) * 3.0);
        }

        double speed = (state == PreviewAnimationState.Happy) ? 7.5 : 3.2;
        double amplitude = (state == PreviewAnimationState.Happy) ? 18.0 : 11.0;
        return (float)(Math.Sin(elapsed * speed) * amplitude);
    }

    private static int ResolveWalkFrameIndex(
        double elapsed,
        PreviewAnimationState state,
        WalkSheetConfig? walkSheet)
    {
        if ((state != PreviewAnimationState.Walk) || (walkSheet is null) || (walkSheet.FrameCount <= 0))
        {
            return 0;
        }

        int fps = (walkSheet.Fps > 0) ? walkSheet.Fps : 12;
        int rawFrame = (int)Math.Floor(elapsed * fps);
        return ((rawFrame % walkSheet.FrameCount) + walkSheet.FrameCount) % walkSheet.FrameCount;
    }

    private static WalkFrameEyeSocket? ResolveWalkEyeSocket(
        PreviewAnimationState state,
        WalkSheetConfig? walkSheet,
        int frameIndex)
    {
        if ((state != PreviewAnimationState.Walk)
            || (walkSheet is null)
            || !walkSheet.EyeTrackingInWalk
            || (walkSheet.FrameEyes.Count == 0))
        {
            return null;
        }

        int safeIndex = frameIndex % walkSheet.FrameEyes.Count;
        return walkSheet.FrameEyes[safeIndex];
    }
}
