namespace XiaoheiDesktopPet.Models;

/// <summary>
/// Represents either the main cat or one of the mini fluff-ball clones.
/// Coordinates (X, Y) represent the bottom-center anchor point of the pet so standing on the taskbar is exact.
/// </summary>
public sealed class PetEntity
{
    public int Id { get; init; }
    public PetKind Kind { get; init; }
    public PetState State { get; set; } = PetState.Idle;

    // Position (bottom-center of the pet in WPF DIPs)
    public double X { get; set; }
    public double Y { get; set; }

    // Velocity (DIPs per second)
    public double Vx { get; set; }
    public double Vy { get; set; }

    // Base geometry
    public double BaseRadius { get; init; }
    public double VisualScale { get; set; } = 1.0;
    public double TargetVisualScale { get; set; } = 1.0;

    // Squash & stretch spring animation
    public double ScaleX { get; set; } = 1.0;
    public double ScaleY { get; set; } = 1.0;
    public double ScaleVelX { get; set; }
    public double ScaleVelY { get; set; }

    // Facing (+1 right, -1 left) & tilt rotation in degrees
    public double Facing { get; set; } = 1.0;
    public double RotationDeg { get; set; }
    public double AngularVelDeg { get; set; }

    // Eye tracking & expression timers
    public double LookOffsetX { get; set; }
    public double LookOffsetY { get; set; }
    public double BlinkTimer { get; set; }
    public double BlinkDuration { get; set; }
    public double HappyTimer { get; set; }
    public double SurprisedTimer { get; set; }
    public double TypingBounceTimer { get; set; }
    public double TypingPoseSeconds { get; set; }

    // Autonomous AI & animation phase
    public double StateTimer { get; set; }
    public double WalkPhase { get; set; }
    public double WalkDistance { get; set; }
    public double WalkCycleProgress { get; set; }
    public double TargetWalkVx { get; set; }
    public double WalkStartVx { get; set; }
    public double WalkTransitionElapsed { get; set; }
    public double WalkTransitionDuration { get; set; }
    public WalkTransitionKind WalkTransitionKind { get; set; }
    public double TailPhase { get; set; }
    public double PeekProgress { get; set; } // 0 = standing normal, 1 = ducked down peeking from taskbar

    // Full 9-bone 60fps skeletal animation rig pose
    public PetRigPose RigPose { get; } = new();

    // Tower stacking & formation indices
    public int StackIndex { get; set; } = -1; // 0 = directly on top of main cat's head
    public double StackSwayX { get; set; }
    public double StackSwayVelX { get; set; }
    public double OrbitAngle { get; set; }

    // Bowling tracking
    public bool BowlingKnocked { get; set; }

    // For mini blobs that use a slight personal tint or calico patch seed
    public int VariantSeed { get; init; }

    public double EffectiveRadius => BaseRadius * VisualScale;

    /// <summary>
    /// Physical circle collision radius matched closely to the visible body silhouette.
    /// </summary>
    public double CollisionRadius => Kind == PetKind.MainCat
        ? EffectiveRadius * 0.96
        : EffectiveRadius * 0.92;

    /// <summary>
    /// Mass scales with area (MainCat is ~3.6x heavier than a MiniBlob, and heavier when MegaMerged).
    /// </summary>
    public double Mass => Kind == PetKind.MainCat
        ? 3.6 * VisualScale * VisualScale
        : 1.0 * VisualScale * VisualScale;

    public double InverseMass => Mass > 0.001 ? 1.0 / Mass : 0.0;

    /// <summary>
    /// Bounciness (coefficient of restitution) on floor, walls, and pet-pet collisions.
    /// </summary>
    public double Restitution => Kind == PetKind.MainCat ? 0.56 : 0.64;

    /// <summary>
    /// Visual &amp; physical center Y (above bottom-center Y).
    /// </summary>
    public double CenterY => Kind == PetKind.MainCat
        ? Y - CollisionRadius * 1.10
        : Y - CollisionRadius * 0.92;

    /// <summary>
    /// Top of the pet's head in screen coordinates (used for stacking blobs).
    /// </summary>
    public double HeadTopY => Kind == PetKind.MainCat
        ? Y - EffectiveRadius * 2.15 * ScaleY
        : Y - EffectiveRadius * 1.65 * ScaleY;

    public void TriggerSquash(double sx, double sy)
    {
        ScaleX = sx;
        ScaleY = sy;
        ScaleVelX = 0;
        ScaleVelY = 0;
    }

    public bool HitTest(Point p, double extraMargin = 6.0)
    {
        if (State == PetState.Merged)
            return false;

        double r = EffectiveRadius + extraMargin;
        if (Kind == PetKind.MainCat)
        {
            // Cover both head and body
            double dx = p.X - X;
            double dy = p.Y - (Y - EffectiveRadius * 1.12);
            return (dx * dx) / (r * r * 1.25) + (dy * dy) / (r * r * 1.35) <= 1.0;
        }
        else
        {
            double cy = Y - EffectiveRadius * (State == PetState.Peeking ? 0.35 : 0.85);
            double dx = p.X - X;
            double dy = p.Y - cy;
            return dx * dx + dy * dy <= (r * 1.15) * (r * 1.15);
        }
    }
}
