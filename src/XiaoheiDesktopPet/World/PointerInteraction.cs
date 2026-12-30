namespace XiaoheiDesktopPet.World;

/// <summary>
/// The pet in the user's hand: dragging and throwing it, or aiming and firing it from the slingshot.
/// </summary>
internal sealed class PointerInteraction
{
    private readonly PetWorld _world;
    private readonly List<PetEntity> _pets;
    private readonly PetFormations _formations;
    private readonly Queue<(Point Pos, double Time)> _dragSamples = new();

    public PetEntity? ActivePet { get; private set; }
    public bool IsSlingshotAiming { get; private set; }
    public Point SlingshotAnchor { get; private set; }
    public Point DragOffset { get; private set; }

    public PointerInteraction(PetWorld world, List<PetEntity> pets, PetFormations formations)
    {
        _world = world;
        _pets = pets;
        _formations = formations;
    }

    private double ActivePower()
        => _world.CurrentFormation == FormationMode.BowlingGame ? PetWorld.SlingshotPowerBowling : PetWorld.SlingshotPowerFree;

    public double PowerFraction
    {
        get
        {
            if (!IsSlingshotAiming || ActivePet == null)
            {
                return 0.0;
            }

            double dx = ActivePet.X - SlingshotAnchor.X;
            double dy = ActivePet.CenterY - SlingshotAnchor.Y;
            return Math.Clamp(Math.Sqrt(dx * dx + dy * dy) / PetWorld.MaxSlingshotPull, 0.0, 1.0);
        }
    }

    public void Begin(PetEntity pet, Point mousePos, bool shiftHeld)
    {
        ActivePet = pet;
        _dragSamples.Clear();
        _dragSamples.Enqueue((new Point(pet.X, pet.Y), _world.Time));

        if (pet.State == PetState.Stacked)
        {
            pet.StackIndex = -1;
            _formations.ReindexStack();
        }

        if (shiftHeld || _world.SlingshotModeArmed)
        {
            IsSlingshotAiming = true;
            pet.State = PetState.SlingshotAim;

            // Elevate the slingshot Y-fork ~148px above the taskbar so the user has full downward pull
            // room to aim steep high-arc shots (and anchor matches the exact fork center 1:1!).
            double localFloor = _world.GetFloorYAt(pet.X, pet.CenterY);
            double centerOffset = pet.Y - pet.CenterY;
            double forkY = Math.Max(140.0, Math.Min(pet.CenterY, localFloor - PetWorld.SlingshotForkHeight));
            SlingshotAnchor = new Point(pet.X, forkY);

            pet.X = SlingshotAnchor.X;
            pet.Y = SlingshotAnchor.Y + centerOffset;
            pet.Vx = 0;
            pet.Vy = 0;
            pet.AngularVelDeg = 0;
            pet.RotationDeg = 0;
            pet.SurprisedTimer = 1.0;
            _world.Sound.PlayBounce();
        }
        else
        {
            IsSlingshotAiming = false;
            pet.State = PetState.Dragging;
            DragOffset = new Point(pet.X - mousePos.X, pet.Y - mousePos.Y);
            pet.Vx = 0;
            pet.Vy = 0;
            pet.AngularVelDeg = 0;
            pet.TriggerSquash(0.86, 1.18);
        }
    }

    public void Update(Point mousePos)
    {
        if (ActivePet == null)
        {
            return;
        }

        if (IsSlingshotAiming)
        {
            // Pull directly relative to SlingshotAnchor (exact center of the elevated Y-fork)
            double centerOffset = ActivePet.Y - ActivePet.CenterY;
            double dx = mousePos.X - SlingshotAnchor.X;
            double dy = mousePos.Y - SlingshotAnchor.Y;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist > PetWorld.MaxSlingshotPull)
            {
                double ratio = PetWorld.MaxSlingshotPull / dist;
                dx *= ratio;
                dy *= ratio;
            }

            double r = ActivePet.CollisionRadius;
            double clampedX = Math.Clamp(SlingshotAnchor.X + dx, r, _world.StageWidth - r);
            double localFloor = _world.GetFloorYAt(clampedX, SlingshotAnchor.Y);
            double clampedCenterY = Math.Clamp(SlingshotAnchor.Y + dy, r, localFloor - centerOffset);

            ActivePet.X = clampedX;
            ActivePet.Y = clampedCenterY + centerOffset;
            ActivePet.Facing = dx <= 0 ? 1.0 : -1.0;

            double stretch = Math.Min(1.0, dist / PetWorld.MaxSlingshotPull);
            ActivePet.ScaleX = 1.0 + stretch * 0.22;
            ActivePet.ScaleY = 1.0 - stretch * 0.16;
            ActivePet.RotationDeg = Math.Atan2(-dy, -dx) * (180.0 / Math.PI) * 0.12;
        }
        else
        {
            double r = ActivePet.CollisionRadius;
            double targetX = Math.Clamp(mousePos.X + DragOffset.X, r, _world.StageWidth - r);
            double wantedY = mousePos.Y + DragOffset.Y;
            double wantedCenterY = wantedY - (ActivePet.Y - ActivePet.CenterY);
            double targetY = Math.Clamp(wantedY, r * 2.0, _world.GetFloorYAt(targetX, wantedCenterY));

            ActivePet.X = targetX;
            ActivePet.Y = targetY;

            SampleDrag(ActivePet);
            var (vx, _) = EstimateDragVelocity(ActivePet);
            ActivePet.RotationDeg = Math.Clamp(vx * 0.024, -26, 26);
        }
    }

    public void Cancel()
    {
        if (ActivePet == null)
        {
            return;
        }

        var pet = ActivePet;
        ActivePet = null;
        _dragSamples.Clear();

        if (IsSlingshotAiming)
        {
            IsSlingshotAiming = false;
            pet.X = SlingshotAnchor.X;
            pet.Y = _world.GetFloorYAt(SlingshotAnchor.X, SlingshotAnchor.Y);
            pet.Vx = 0;
            pet.Vy = 0;
            pet.AngularVelDeg = 0;
            pet.RotationDeg = 0;
            pet.State = PetState.Idle;
            pet.TriggerSquash(1.14, 0.88);
            _world.SpawnFloatingText(pet.X, pet.HeadTopY - 14, "Đã hủy", Color.FromRgb(148, 163, 184));
        }
        else
        {
            pet.State = PetState.Flying;
            pet.Vx = 0;
            pet.Vy = 0;
        }
    }

    public bool End(bool wasClickWithoutDrag)
    {
        if (ActivePet == null)
        {
            return false;
        }

        var pet = ActivePet;
        ActivePet = null;

        if (IsSlingshotAiming)
        {
            IsSlingshotAiming = false;
            double pullX = pet.X - SlingshotAnchor.X;
            double pullY = pet.CenterY - SlingshotAnchor.Y;
            double pullDist = Math.Sqrt(pullX * pullX + pullY * pullY);

            if (pullDist > 14.0)
            {
                double power = ActivePower();
                pet.Vx = -pullX * power;
                pet.Vy = -pullY * power;
                pet.State = PetState.Flying;
                pet.AngularVelDeg = Math.Clamp((pet.Vx / Math.Max(12, pet.CollisionRadius)) * 18.0, -320, 320);
                pet.SurprisedTimer = 1.1;
                pet.TriggerSquash(0.76, 1.30);

                _world.SpawnBurst(SlingshotAnchor.X, SlingshotAnchor.Y, ParticleKind.Sparkle, 7, Color.FromRgb(255, 198, 92));
                _world.Sound.PlayLaunch();

                if (_world.CurrentFormation != FormationMode.BowlingGame)
                {
                    _world.SlingshotModeArmed = false;
                }

                _world.NotifyStateChanged();
                return true;
            }
            else
            {
                pet.X = SlingshotAnchor.X;
                pet.Y = _world.GetFloorYAt(SlingshotAnchor.X, SlingshotAnchor.Y);
                pet.State = PetState.Idle;
                pet.RotationDeg = 0;
                return false;
            }
        }

        if (wasClickWithoutDrag)
        {
            pet.State = PetState.Idle;
            pet.RotationDeg = 0;
            _world.PokePet(pet);
            return false;
        }

        // The mouse reports nothing while it is still, so without this a pause would not take the speed away.
        SampleDrag(pet);
        var (throwVx, throwVy) = EstimateDragVelocity(pet);
        _dragSamples.Clear();
        pet.Vx = throwVx * 0.78;
        pet.Vy = throwVy * 0.78;

        double localFloor = _world.GetFloorYAt(pet.X, pet.CenterY);
        if (Math.Abs(pet.Vx) > 65 || Math.Abs(pet.Vy) > 65 || pet.Y < localFloor - 4)
        {
            pet.State = PetState.Flying;
            pet.AngularVelDeg = Math.Clamp((pet.Vx / Math.Max(12, pet.CollisionRadius)) * 14.0, -240, 240);
        }
        else
        {
            pet.State = PetState.Idle;
            pet.Y = localFloor;
            pet.Vx = 0;
            pet.Vy = 0;
            pet.RotationDeg = 0;
            pet.TriggerSquash(1.18, 0.84);
        }

        return true;
    }

    private void SampleDrag(PetEntity pet)
    {
        _dragSamples.Enqueue((new Point(pet.X, pet.Y), _world.Time));
        while (_dragSamples.Count > 2 && _world.Time - _dragSamples.Peek().Time > 0.065)
        {
            _dragSamples.Dequeue();
        }
    }

    private (double Vx, double Vy) EstimateDragVelocity(PetEntity pet)
    {
        if (_dragSamples.Count < 2)
        {
            return (0, 0);
        }

        var oldest = _dragSamples.Peek();
        double elapsed = _world.Time - oldest.Time;
        if (elapsed < 0.008)
        {
            return (0, 0);
        }

        double vx = (pet.X - oldest.Pos.X) / elapsed;
        double vy = (pet.Y - oldest.Pos.Y) / elapsed;
        return (Math.Clamp(vx, -1350, 1350), Math.Clamp(vy, -1350, 700));
    }

    /// <summary>
    /// Simulates the exact same symplectic Euler + air drag + floor/wall/ceiling + pet/pin collision
    /// integrator as <see cref="PetPhysics"/> up to the first impact point so the dotted trajectory
    /// and target reticle match real flight pixel-for-pixel!
    /// </summary>
    public PetWorld.SlingshotTrajectoryResult PreviewTrajectory(int maxDots)
    {
        var pts = new List<Point>(maxDots);
        if (!IsSlingshotAiming || ActivePet == null)
        {
            return new PetWorld.SlingshotTrajectoryResult(pts, null, false, 0.0);
        }

        double pullX = ActivePet.X - SlingshotAnchor.X;
        double pullY = ActivePet.CenterY - SlingshotAnchor.Y;
        double pullDist = Math.Sqrt(pullX * pullX + pullY * pullY);
        double powerFrac = Math.Clamp(pullDist / PetWorld.MaxSlingshotPull, 0.0, 1.0);
        if (pullDist <= 14.0)
        {
            return new PetWorld.SlingshotTrajectoryResult(pts, null, false, powerFrac);
        }

        double power = ActivePower();
        double vx = -pullX * power;
        double vy = -pullY * power;
        double x = ActivePet.X;
        double y = ActivePet.Y;
        double r = ActivePet.CollisionRadius;
        double centerOffset = ActivePet.Y - ActivePet.CenterY;

        const double simDt = 1.0 / 240.0; // Matches 60fps * 4 sub-steps
        const int stepsPerDot = 7;        // ~29ms between dots (~1.16s total flight preview)

        for (int dot = 0; dot < maxDots; dot++)
        {
            for (int s = 0; s < stepsPerDot; s++)
            {
                double drag = Math.Max(0.0, 1.0 - PetWorld.AirDrag * simDt);
                vx *= drag;
                vy = (vy + PetWorld.Gravity * simDt) * drag;
                x += vx * simDt;
                y += vy * simDt;

                double cy = y - centerOffset;

                // 1. Check collision with other pets / Bowling pins first
                for (int i = 0; i < _pets.Count; i++)
                {
                    var other = _pets[i];
                    if (other == ActivePet || other.State == PetState.Merged)
                    {
                        continue;
                    }

                    double ox = other.X - x;
                    double oy = other.CenterY - cy;
                    double minDist = r + other.CollisionRadius;
                    if (ox * ox + oy * oy <= minDist * minDist)
                    {
                        var impact = new Point(x, cy);
                        return new PetWorld.SlingshotTrajectoryResult(pts, impact, true, powerFrac);
                    }
                }

                // 2. Side walls or ceiling
                double topLimit = r + centerOffset;
                if (x <= r || x >= _world.StageWidth - r || y <= topLimit)
                {
                    double ix = Math.Clamp(x, r, _world.StageWidth - r);
                    double iy = Math.Max(topLimit, y) - centerOffset;
                    return new PetWorld.SlingshotTrajectoryResult(pts, new Point(ix, iy), false, powerFrac);
                }

                // 3. Taskbar floor
                double simFloor = _world.GetFloorYAt(x, y - centerOffset);
                if ((vy >= 0) && (y >= simFloor))
                {
                    return new PetWorld.SlingshotTrajectoryResult(pts, new Point(x, simFloor - centerOffset), false, powerFrac);
                }
            }

            pts.Add(new Point(x, y - centerOffset));
        }

        return new PetWorld.SlingshotTrajectoryResult(pts, pts.Count > 0 ? pts[^1] : null, false, powerFrac);
    }
}
