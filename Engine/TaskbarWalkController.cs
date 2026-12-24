using XiaoheiDesktopPet.Contracts;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Engine;

/// <summary>
/// Manages autonomous taskbar locomotion with scale-invariant Root-Motion Hybrid playback,
/// smooth start/stop/turn velocity easing, contact-frame starts, and squash-and-stretch transitions.
/// </summary>
public sealed class TaskbarWalkController
{
    public const double StartEaseDurationSeconds = 0.18;
    public const double StopEaseDurationSeconds = 0.18;
    public const double TurnEaseDurationSeconds = 0.20;

    private const double EdgeBiasMargin = 140.0;
    private const double EdgeMarginPadding = 16.0;
    private const double MinSpeedJitterMultiplier = 0.90;
    private const double SpeedJitterSpan = 0.20;
    private const double StartSquashX = 1.06;
    private const double StartSquashY = 0.94;
    private const double StopSquashX = 1.07;
    private const double StopSquashY = 0.93;
    private const double TurnSquashX = 0.92;
    private const double TurnSquashY = 1.08;

    private readonly Random _rng;

    public TaskbarWalkController(Random? rng = null)
    {
        _rng = rng ?? Random.Shared;
    }

    public void BeginWalk(PetEntity pet, double stageWidth, WalkSheetConfig? walkConfig)
    {
        ArgumentNullException.ThrowIfNull(pet);

        double dir = _rng.NextDouble() > 0.5 ? 1.0 : -1.0;
        if (pet.X < EdgeBiasMargin)
        {
            dir = 1.0;
        }
        else if (pet.X > stageWidth - EdgeBiasMargin)
        {
            dir = -1.0;
        }

        double speed = SelectWalkSpeed(pet, walkConfig);

        // Reset cycle progress so every walk begins cleanly on contact frame 0.
        pet.WalkCycleProgress = 0.0;
        pet.WalkPhase = 0.0;
        pet.State = PetState.Walking;
        pet.Facing = dir;
        pet.TargetWalkVx = dir * speed;
        pet.WalkStartVx = 0.0;
        pet.Vx = 0.0;
        pet.WalkTransitionKind = WalkTransitionKind.Starting;
        pet.WalkTransitionElapsed = 0.0;
        pet.WalkTransitionDuration = StartEaseDurationSeconds;
        pet.StateTimer = 2.2 + (_rng.NextDouble() * 3.8);
        pet.TriggerSquash(StartSquashX, StartSquashY);
    }

    public void UpdateAutonomousTaskbarPet(
        PetEntity pet,
        double dt,
        double stageWidth,
        Func<double, double> getFloorYAt,
        WalkSheetConfig? walkConfig,
        Action<PetEntity> onIdleTimerElapsed)
    {
        ArgumentNullException.ThrowIfNull(pet);
        ArgumentNullException.ThrowIfNull(getFloorYAt);
        ArgumentNullException.ThrowIfNull(onIdleTimerElapsed);

        pet.PeekProgress *= Math.Pow(0.02, dt);

        double localFloor = getFloorYAt(pet.X);
        if (pet.Y < localFloor - 14.0)
        {
            pet.WalkTransitionKind = WalkTransitionKind.None;
            pet.State = PetState.Flying;
            return;
        }

        pet.Y += (localFloor - pet.Y) * Math.Min(1.0, dt * 14.0);
        pet.StateTimer -= dt;

        if (pet.State == PetState.Walking)
        {
            UpdateWalking(pet, dt, stageWidth, walkConfig);
        }
        else
        {
            pet.WalkTransitionKind = WalkTransitionKind.None;
            pet.RotationDeg *= Math.Pow(0.04, dt);
            if (pet.StateTimer <= 0.0)
            {
                onIdleTimerElapsed(pet);
            }
        }
    }

    private double SelectWalkSpeed(PetEntity pet, WalkSheetConfig? walkConfig)
    {
        if ((pet.Kind == PetKind.MainCat) && (walkConfig?.StrideWidthRatio is > 0.0))
        {
            double naturalSpeed = WalkSheetPlayback.ComputeNaturalWalkSpeed(
                walkConfig,
                pet.BaseRadius,
                pet.VisualScale);
            if (naturalSpeed > 1e-3)
            {
                return naturalSpeed * (MinSpeedJitterMultiplier + (_rng.NextDouble() * SpeedJitterSpan));
            }
        }

        return pet.Kind == PetKind.MainCat
            ? 58.0 + (_rng.NextDouble() * 35.0)
            : 46.0 + (_rng.NextDouble() * 42.0);
    }

    private void UpdateWalking(PetEntity pet, double dt, double stageWidth, WalkSheetConfig? walkConfig)
    {
        if (pet.WalkTransitionKind != WalkTransitionKind.None)
        {
            pet.WalkTransitionElapsed += dt;
            double duration = pet.WalkTransitionDuration;
            double t = duration > 1e-6
                ? Math.Clamp(pet.WalkTransitionElapsed / duration, 0.0, 1.0)
                : 1.0;
            double eased = SmoothStep(t);
            pet.Vx = pet.WalkStartVx + ((pet.TargetWalkVx - pet.WalkStartVx) * eased);

            if ((pet.WalkTransitionKind == WalkTransitionKind.Turning) && (t >= 0.5))
            {
                pet.Facing = pet.TargetWalkVx >= 0.0 ? 1.0 : -1.0;
            }

            if (t >= 1.0)
            {
                if (pet.WalkTransitionKind == WalkTransitionKind.Stopping)
                {
                    pet.Vx = 0.0;
                    pet.TargetWalkVx = 0.0;
                    pet.WalkTransitionKind = WalkTransitionKind.None;
                    pet.State = PetState.Idle;
                    pet.StateTimer = 2.0 + (_rng.NextDouble() * 4.5);
                    return;
                }

                pet.Vx = pet.TargetWalkVx;
                pet.Facing = pet.TargetWalkVx >= 0.0 ? 1.0 : -1.0;
                pet.WalkTransitionKind = WalkTransitionKind.None;
            }
        }

        double prevX = pet.X;
        pet.X += pet.Vx * dt;

        double margin = pet.CollisionRadius + EdgeMarginPadding;
        double maxMargin = Math.Max(margin, stageWidth - margin);

        if ((pet.X < margin)
            && (pet.TargetWalkVx < 0.0)
            && (pet.WalkTransitionKind != WalkTransitionKind.Turning)
            && (pet.WalkTransitionKind != WalkTransitionKind.Stopping))
        {
            pet.X = margin;
            BeginEdgeTurn(pet, newDir: 1.0);
        }
        else if ((pet.X > maxMargin)
            && (pet.TargetWalkVx > 0.0)
            && (pet.WalkTransitionKind != WalkTransitionKind.Turning)
            && (pet.WalkTransitionKind != WalkTransitionKind.Stopping))
        {
            pet.X = maxMargin;
            BeginEdgeTurn(pet, newDir: -1.0);
        }
        else
        {
            pet.X = Math.Clamp(pet.X, margin, maxMargin);
        }

        double distanceMoved = Math.Abs(pet.X - prevX);
        pet.WalkDistance += distanceMoved;
        pet.WalkPhase += dt * (pet.Kind == PetKind.MainCat ? 8.0 : 11.5);

        if ((pet.Kind == PetKind.MainCat) && (walkConfig?.StrideWidthRatio is > 0.0))
        {
            pet.WalkCycleProgress = WalkSheetPlayback.AdvanceCycleProgress(
                pet.WalkCycleProgress,
                distanceMoved,
                walkConfig,
                pet.BaseRadius,
                pet.VisualScale,
                dt);
        }

        // Keep physics rotation clean during walking; decorative tilt is applied in the renderer.
        pet.RotationDeg *= Math.Pow(0.04, dt);

        if ((pet.StateTimer <= 0.0) && (pet.WalkTransitionKind != WalkTransitionKind.Stopping))
        {
            BeginStop(pet);
        }
    }

    private static void BeginStop(PetEntity pet)
    {
        pet.WalkTransitionKind = WalkTransitionKind.Stopping;
        pet.WalkTransitionElapsed = 0.0;
        pet.WalkTransitionDuration = StopEaseDurationSeconds;
        pet.WalkStartVx = pet.Vx;
        pet.TargetWalkVx = 0.0;
        pet.TriggerSquash(StopSquashX, StopSquashY);
    }

    private static void BeginEdgeTurn(PetEntity pet, double newDir)
    {
        double cruiseSpeed = Math.Abs(pet.TargetWalkVx) > 1.0
            ? Math.Abs(pet.TargetWalkVx)
            : Math.Abs(pet.Vx);
        pet.WalkTransitionKind = WalkTransitionKind.Turning;
        pet.WalkTransitionElapsed = 0.0;
        pet.WalkTransitionDuration = TurnEaseDurationSeconds;
        pet.WalkStartVx = pet.Vx;
        pet.TargetWalkVx = newDir * cruiseSpeed;
        pet.TriggerSquash(TurnSquashX, TurnSquashY);
    }

    private static double SmoothStep(double t)
    {
        return t * t * (3.0 - (2.0 * t));
    }
}
