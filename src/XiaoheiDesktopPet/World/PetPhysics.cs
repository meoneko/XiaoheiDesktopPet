namespace XiaoheiDesktopPet.World;

/// <summary>
/// Moves the pets that fly: gravity, walls and floors, collisions between pets, and what a hit knocks over.
/// </summary>
internal sealed class PetPhysics
{
    private const int PhysicsSubSteps = 4;
    private const int SolverIterations = 3;

    private readonly PetWorld _world;
    private readonly List<PetEntity> _pets;
    private readonly PointerInteraction _pointer;
    private readonly PetFormations _formations;
    private readonly Random _rng;

    private double _lastBounceSoundTime;
    private double _lastHitSoundTime;

    private PetEntity MainCat => _world.MainCat;

    public PetPhysics(
        PetWorld world, List<PetEntity> pets, PointerInteraction pointer, PetFormations formations, Random rng)
    {
        _world = world;
        _pets = pets;
        _pointer = pointer;
        _formations = formations;
        _rng = rng;
    }

    // Sub-steps keep a fast body from passing through another between two frames.
    public void Step(double dt)
    {
        double subDt = dt / PhysicsSubSteps;
        for (int step = 0; step < PhysicsSubSteps; step++)
        {
            // Check whether any upper-tier bowling pins lost their physical support underneath
            CheckUnsupportedBowlingPins();

            for (int i = 0; i < _pets.Count; i++)
            {
                var p = _pets[i];
                if (p == _pointer.ActivePet || p.State == PetState.Merged)
                {
                    continue;
                }

                if (p.State == PetState.Flying)
                {
                    StepFlyingBody(p, subDt);
                }
                else if (p.State == PetState.BowlingPin)
                {
                    p.RotationDeg = Math.Sin(_world.Time * 2.6 + p.Id) * 1.6;
                }
            }

            for (int iter = 0; iter < SolverIterations; iter++)
            {
                ResolvePairwiseCollisions(isFirstIteration: iter == 0);
            }
        }
    }

    // Slow bodies on the floor go back to Idle.
    public void Settle()
    {
        foreach (var pet in _pets)
        {
            if (pet.State != PetState.Flying || pet == _pointer.ActivePet)
            {
                continue;
            }

            double localFloor = _world.GetFloorYAt(pet.X, pet.CenterY);
            bool onFloor = pet.Y >= localFloor - 0.8;
            if (onFloor && Math.Abs(pet.Vy) < 12.0 && Math.Abs(pet.Vx) < 16.0)
            {
                pet.Y = localFloor;
                pet.Vx = 0;
                pet.Vy = 0;
                pet.AngularVelDeg = 0;
                pet.RotationDeg = 0;
                pet.State = PetState.Idle;
                pet.StateTimer = 2.0 + _rng.NextDouble() * 3.0;
                pet.TriggerSquash(1.12, 0.89);
            }
        }
    }

    private void StepFlyingBody(PetEntity pet, double dt)
    {
        double drag = Math.Max(0.0, 1.0 - PetWorld.AirDrag * dt);
        pet.Vx *= drag;
        pet.Vy = (pet.Vy + PetWorld.Gravity * dt) * drag;

        pet.X += pet.Vx * dt;
        pet.Y += pet.Vy * dt;
        pet.RotationDeg += pet.AngularVelDeg * dt;

        double r = pet.CollisionRadius;
        double centerOffset = pet.Y - pet.CenterY;
        double restitution = pet.Restitution;

        // Left & right walls
        if (pet.X < r)
        {
            pet.X = r;
            if (pet.Vx < 0)
            {
                double impact = Math.Abs(pet.Vx);
                pet.Vx = impact * restitution;
                pet.AngularVelDeg = -pet.AngularVelDeg * 0.65;
                if (impact > 110)
                {
                    pet.TriggerSquash(0.78, 1.24);
                    PlayBounceThrottled();
                }
            }
        }
        else if (pet.X > _world.StageWidth - r)
        {
            pet.X = _world.StageWidth - r;
            if (pet.Vx > 0)
            {
                double impact = Math.Abs(pet.Vx);
                pet.Vx = -impact * restitution;
                pet.AngularVelDeg = -pet.AngularVelDeg * 0.65;
                if (impact > 110)
                {
                    pet.TriggerSquash(0.78, 1.24);
                    PlayBounceThrottled();
                }
            }
        }

        // Top ceiling
        double topLimit = r + centerOffset;
        if (pet.Y < topLimit)
        {
            pet.Y = topLimit;
            if (pet.Vy < 0)
            {
                pet.Vy = Math.Abs(pet.Vy) * restitution;
                pet.TriggerSquash(1.22, 0.80);
            }
        }

        // Taskbar floor collision with velocity-dependent restitution & rolling friction
        double localFloor = _world.GetFloorYAt(pet.X, pet.CenterY);
        if ((pet.Vy >= 0) && (pet.Y >= localFloor))
        {
            pet.Y = localFloor;
            if (pet.Vy > 95.0)
            {
                double impact = pet.Vy;
                pet.Vy = -impact * restitution;
                pet.Vx *= 0.86; // Tangential bounce friction
                pet.AngularVelDeg = (pet.Vx / Math.Max(12, r)) * (180.0 / Math.PI) * 0.35;
                double sq = Math.Clamp(impact / 750.0, 0.08, 0.32);
                pet.TriggerSquash(1.0 + sq, 1.0 - sq * 0.85);
                PlayBounceThrottled();
            }
            else
            {
                pet.Vy = 0;
                // Smooth Coulomb rolling friction on the taskbar
                double frictionDecel = 560.0 * dt;
                if (Math.Abs(pet.Vx) <= frictionDecel)
                {
                    pet.Vx = 0;
                }
                else
                {
                    pet.Vx -= Math.Sign(pet.Vx) * frictionDecel;
                }

                // Roll smoothly toward upright as horizontal speed decays
                pet.AngularVelDeg = (pet.Vx / Math.Max(12, r)) * (180.0 / Math.PI) * 0.25;
                if (Math.Abs(pet.Vx) < 90)
                {
                    // Gently right the pet's tilt to 0 deg
                    double normRot = ((pet.RotationDeg + 180.0) % 360.0 + 360.0) % 360.0 - 180.0;
                    pet.RotationDeg = normRot * Math.Pow(0.008, dt);
                    pet.AngularVelDeg *= 0.5;
                }
            }
        }
    }

    private void CheckUnsupportedBowlingPins()
    {
        for (int i = 0; i < _pets.Count; i++)
        {
            var pin = _pets[i];
            if (pin.State != PetState.BowlingPin)
            {
                continue;
            }

            // Ground-tier pins are supported by the taskbar floor
            if (pin.Y >= _world.GetFloorYAt(pin.X, pin.CenterY) - 4.0)
            {
                continue;
            }

            // Upper-tier pins need at least one intact pin or body directly underneath supporting them
            bool hasSupport = false;
            double r = pin.CollisionRadius;
            for (int j = 0; j < _pets.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                var other = _pets[j];
                if (other.State == PetState.Merged)
                {
                    continue;
                }

                double dy = other.Y - pin.Y; // positive when 'other' is below 'pin'
                double dx = Math.Abs(other.X - pin.X);
                if (dy > r * 0.7 && dy < r * 2.25 && dx < r * 1.45)
                {
                    hasSupport = true;
                    break;
                }
            }

            if (!hasSupport)
            {
                // Lost footing -> fall naturally under gravity and count as knocked!
                pin.State = PetState.Flying;
                pin.Vy = 25.0;
                pin.Vx += (_rng.NextDouble() - 0.5) * 45.0;
                pin.AngularVelDeg = (_rng.NextDouble() - 0.5) * 140.0;
                KnockPin(pin);
            }
        }
    }

    /// <summary>
    /// True symmetric pairwise 2D circle collision solver with mass-weighted Baumgarte positional
    /// separation, restitution impulse, Coulomb tangential friction, and realistic chain reactions.
    /// </summary>
    private void ResolvePairwiseCollisions(bool isFirstIteration)
    {
        const double slop = 0.35;
        const double correctionPercent = 0.72;
        const double frictionMu = 0.28;

        for (int i = 0; i < _pets.Count; i++)
        {
            var a = _pets[i];
            if (!CanTouch(a))
            {
                continue;
            }

            for (int j = i + 1; j < _pets.Count; j++)
            {
                var b = _pets[j];
                if (!CanTouch(b))
                {
                    continue;
                }

                // Two pets in the same intact tower stack or same resting bowling pyramid are intentionally touching
                if (a.State == PetState.Stacked && b.State == PetState.Stacked)
                {
                    continue;
                }

                if ((a == MainCat && b.State == PetState.Stacked) || (b == MainCat && a.State == PetState.Stacked))
                {
                    continue;
                }

                if (a.State == PetState.BowlingPin && b.State == PetState.BowlingPin)
                {
                    continue;
                }

                // Ignore active dragged/aiming pet collisions so user can position freely
                if (a == _pointer.ActivePet || b == _pointer.ActivePet)
                {
                    continue;
                }

                bool aDynamic = a.State == PetState.Flying;
                bool bDynamic = b.State == PetState.Flying;

                // Soft taskbar crowd-separation when both are non-flying (Idle/Walking),
                // so pets don't walk straight through each other
                if (!aDynamic && !bDynamic)
                {
                    if ((a.State == PetState.Idle || a.State == PetState.Walking) &&
                        (b.State == PetState.Idle || b.State == PetState.Walking))
                    {
                        double gdx = b.X - a.X;
                        double minSep = (a.CollisionRadius + b.CollisionRadius) * 0.88;
                        if (Math.Abs(gdx) < minSep && Math.Abs(a.Y - b.Y) < 20)
                        {
                            double dir = gdx >= 0 ? 1.0 : -1.0;
                            double push = (minSep - Math.Abs(gdx)) * 0.12;
                            a.X = Math.Clamp(a.X - dir * push, a.CollisionRadius, _world.StageWidth - a.CollisionRadius);
                            b.X = Math.Clamp(b.X + dir * push, b.CollisionRadius, _world.StageWidth - b.CollisionRadius);
                        }
                    }
                    continue;
                }

                double dx = b.X - a.X;
                double dy = b.CenterY - a.CenterY;
                double minDist = a.CollisionRadius + b.CollisionRadius;
                double distSq = dx * dx + dy * dy;

                if (distSq >= minDist * minDist)
                {
                    continue;
                }

                double dist = Math.Sqrt(distSq);
                double nx, ny;
                if (dist > 0.0001)
                {
                    nx = dx / dist;
                    ny = dy / dist;
                }
                else
                {
                    nx = 1.0;
                    ny = 0.0;
                    dist = 0.0001;
                }

                double penetration = minDist - dist;

                // Wake struck static targets on first solver iteration before resolving impulse
                if (isFirstIteration)
                {
                    double relSpeed = Math.Sqrt((b.Vx - a.Vx) * (b.Vx - a.Vx) + (b.Vy - a.Vy) * (b.Vy - a.Vy));
                    if (relSpeed > 45.0)
                    {
                        WakeStruckTarget(striker: a, target: b);
                        WakeStruckTarget(striker: b, target: a);
                    }
                }

                // 1. Positional correction (prevents sinking, jitter, and sticking)
                double invMassA = a.InverseMass;
                double invMassB = b.InverseMass;
                double invMassSum = invMassA + invMassB;
                if (invMassSum <= 0.0)
                {
                    continue;
                }

                double corrMag = Math.Max(0.0, penetration - slop) / invMassSum * correctionPercent;
                double corrX = nx * corrMag;
                double corrY = ny * corrMag;

                a.X = Math.Clamp(a.X - corrX * invMassA, a.CollisionRadius, _world.StageWidth - a.CollisionRadius);
                a.Y = Math.Min(_world.GetFloorYAt(a.X, a.CenterY), a.Y - corrY * invMassA);
                b.X = Math.Clamp(b.X + corrX * invMassB, b.CollisionRadius, _world.StageWidth - b.CollisionRadius);
                b.Y = Math.Min(_world.GetFloorYAt(b.X, b.CenterY), b.Y + corrY * invMassB);

                // 2. Relative velocity along contact normal
                double rvx = b.Vx - a.Vx;
                double rvy = b.Vy - a.Vy;
                double velAlongNormal = rvx * nx + rvy * ny;

                // Do not apply separating impulse if already moving apart
                if (velAlongNormal > 0)
                {
                    continue;
                }

                // Zero restitution for gentle resting contact to prevent micro-bouncing
                double impactSpeed = -velAlongNormal;
                double e = impactSpeed < 65.0 ? 0.0 : Math.Min(a.Restitution, b.Restitution);

                double jImpulse = -(1.0 + e) * velAlongNormal / invMassSum;
                double ix = jImpulse * nx;
                double iy = jImpulse * ny;

                a.Vx -= ix * invMassA;
                a.Vy -= iy * invMassA;
                b.Vx += ix * invMassB;
                b.Vy += iy * invMassB;

                // 3. Tangential Coulomb friction + realistic spin transfer
                double tx = rvx - velAlongNormal * nx;
                double ty = rvy - velAlongNormal * ny;
                double tLen = Math.Sqrt(tx * tx + ty * ty);
                if (tLen > 0.001)
                {
                    tx /= tLen;
                    ty /= tLen;
                    double jt = -(rvx * tx + rvy * ty) / invMassSum;
                    double maxFriction = jImpulse * frictionMu;
                    jt = Math.Clamp(jt, -maxFriction, maxFriction);

                    a.Vx -= jt * tx * invMassA;
                    a.Vy -= jt * ty * invMassA;
                    b.Vx += jt * tx * invMassB;
                    b.Vy += jt * ty * invMassB;

                    a.AngularVelDeg = Math.Clamp(a.AngularVelDeg - jt * 0.25, -360, 360);
                    b.AngularVelDeg = Math.Clamp(b.AngularVelDeg + jt * 0.25, -360, 360);
                }

                // 4. Visual squash & crisp hit feedback on significant impacts
                if (isFirstIteration && impactSpeed > 135.0)
                {
                    double sq = Math.Clamp(impactSpeed / 950.0, 0.08, 0.26);
                    a.TriggerSquash(1.0 + sq * Math.Abs(ny), 1.0 - sq * Math.Abs(ny) + sq * 0.4 * Math.Abs(nx));
                    b.TriggerSquash(1.0 + sq * Math.Abs(ny), 1.0 - sq * Math.Abs(ny) + sq * 0.4 * Math.Abs(nx));

                    if (impactSpeed > 220.0)
                    {
                        double hitX = (a.X + b.X) * 0.5;
                        double hitY = (a.CenterY + b.CenterY) * 0.5;
                        _world.SpawnBurst(hitX, hitY, ParticleKind.HitStar, 4, Color.FromRgb(255, 212, 86));
                        PlayHitThrottled();
                    }
                }
            }
        }
    }

    private static bool CanTouch(PetEntity pet)
        => pet.State is not (PetState.Merged or PetState.Peeking or PetState.Orbiting or PetState.Recalling);

    private void WakeStruckTarget(PetEntity striker, PetEntity target)
    {
        if (striker.State != PetState.Flying)
        {
            return;
        }

        if (target.State == PetState.Stacked)
        {
            // Topple the tower from the struck blob upward!
            int hitIdx = Math.Max(0, target.StackIndex);
            ToppleTowerFrom(hitIdx, striker.Vx);
        }
        else if (target.State == PetState.BowlingPin)
        {
            target.State = PetState.Flying;
            target.SurprisedTimer = 1.0;
            KnockPin(target);
        }
        else if (target.State == PetState.Idle || target.State == PetState.Walking || target.State == PetState.Sleeping)
        {
            target.State = PetState.Flying;
            target.SurprisedTimer = 0.85;
        }
    }

    private void ToppleTowerFrom(int startStackIndex, double impactVx)
    {
        bool anyToppled = false;
        foreach (var blob in _pets.Where(p => p.State == PetState.Stacked && p.StackIndex >= startStackIndex))
        {
            int heightAboveHit = blob.StackIndex - startStackIndex;
            blob.State = PetState.Flying;
            blob.StackIndex = -1;
            // Realistic whip effect: blobs higher above the hit point tip gently while the hit blob takes direct impulse
            blob.Vx = impactVx * (0.28 / (1.0 + heightAboveHit * 0.35)) + (_rng.NextDouble() - 0.5) * 90;
            blob.Vy = -90 - heightAboveHit * 28;
            blob.AngularVelDeg = Math.Clamp(blob.Vx * 0.4, -320, 320);
            blob.SurprisedTimer = 1.0;
            anyToppled = true;
        }

        if (anyToppled)
        {
            _world.SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 60, "Đổ tháp rồi!!", Color.FromRgb(230, 92, 92));
            PlayHitThrottled();
        }
    }

    private void PlayBounceThrottled()
    {
        if (_world.Time - _lastBounceSoundTime < 0.065)
        {
            return;
        }

        _lastBounceSoundTime = _world.Time;
        _world.Sound.PlayBounce();
    }

    private void PlayHitThrottled()
    {
        if (_world.Time - _lastHitSoundTime < 0.055)
        {
            return;
        }

        _lastHitSoundTime = _world.Time;
        _world.Sound.PlayBowlingHit();
    }

    private void KnockPin(PetEntity pin)
    {
        if (pin.BowlingKnocked)
        {
            return;
        }

        PlayHitThrottled();
        _formations.CountKnockedPin(pin);
    }
}
