namespace XiaoheiDesktopPet.World;

/// <summary>
/// The group tricks: which one is on, where it puts each pet, and the score of the bowling game.
/// </summary>
internal sealed class PetFormations
{
    private readonly PetWorld _world;
    private readonly List<PetEntity> _pets;
    private readonly Random _rng;
    private bool _strikeAnnounced;

    public FormationMode CurrentFormation { get; private set; } = FormationMode.TowerStack;
    public int BowlingPinsTotal { get; private set; }
    public int BowlingPinsKnocked { get; private set; }

    private PetEntity MainCat => _world.MainCat;

    public PetFormations(PetWorld world, List<PetEntity> pets, Random rng)
    {
        _world = world;
        _pets = pets;
        _rng = rng;
    }

    public void ArrangeShowcase()
    {
        CurrentFormation = FormationMode.TowerStack;
        var minis = _pets.Where(p => p.Kind == PetKind.MiniBlob).ToList();

        for (int i = 0; i < minis.Count; i++)
        {
            var blob = minis[i];
            blob.State = PetState.Stacked;
            blob.StackIndex = i;
            blob.PeekProgress = 0.0;
            blob.X = MainCat.X;
            blob.Y = MainCat.HeadTopY - blob.StackIndex * (blob.EffectiveRadius * 1.48);
        }
    }

    public void Set(FormationMode mode)
    {
        CurrentFormation = mode;
        _world.SlingshotModeArmed = mode == FormationMode.BowlingGame;
        _strikeAnnounced = false;
        MainCat.TargetVisualScale = mode == FormationMode.MegaMerged ? 1.62 : 1.0;

        var minis = _pets.Where(p => p.Kind == PetKind.MiniBlob).ToList();

        foreach (var m in minis)
        {
            if (m.State == PetState.Merged)
            {
                m.X = MainCat.X + (_rng.NextDouble() - 0.5) * 40;
                m.Y = MainCat.CenterY;
            }
            m.BowlingKnocked = false;
            m.PeekProgress = 0;
            m.StackIndex = -1;
            m.RotationDeg = 0;
            m.AngularVelDeg = 0;
        }

        switch (mode)
        {
            case FormationMode.FreeRoam:
                MainCat.State = PetState.Idle;
                foreach (var m in minis)
                {
                    m.State = PetState.Flying;
                    m.Vx = (_rng.NextDouble() - 0.5) * 320;
                    m.Vy = -260 - _rng.NextDouble() * 220;
                    m.TriggerSquash(0.84, 1.20);
                }
                _world.Sound.PlayBounce();
                break;

            case FormationMode.TowerStack:
                MainCat.State = PetState.Idle;
                MainCat.Y = _world.GetFloorYAt(MainCat.X, MainCat.CenterY);
                MainCat.Vx = 0;
                MainCat.Vy = 0;
                MainCat.RotationDeg = 0;
                MainCat.AngularVelDeg = 0;
                for (int i = 0; i < minis.Count; i++)
                {
                    minis[i].State = PetState.Stacked;
                    minis[i].StackIndex = i;
                    minis[i].StackSwayX = (_rng.NextDouble() - 0.5) * 14;
                    minis[i].Vx = 0;
                    minis[i].Vy = 0;
                    minis[i].TriggerSquash(1.22, 0.78);
                }
                _world.Sound.PlayStackPop(minis.Count - 1); // One per blob, all at once, would clip.
                double towerTopY = MainCat.HeadTopY - minis.Count * 24;
                _world.SpawnFloatingText(MainCat.X, towerTopY - 18, "Xếp tháp!", Color.FromRgb(215, 118, 45));
                break;

            case FormationMode.ParadeLine:
                MainCat.State = PetState.Walking;
                MainCat.Vx = MainCat.Facing * 95;
                MainCat.StateTimer = 6.0;
                for (int i = 0; i < minis.Count; i++)
                {
                    minis[i].State = PetState.Parade;
                    minis[i].StackIndex = i;
                    minis[i].TriggerSquash(1.15, 0.86);
                }
                _world.SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 18, "Diễu hành!", Color.FromRgb(48, 128, 195));
                _world.Sound.PlayRecall();
                break;

            case FormationMode.OrbitRing:
                MainCat.State = PetState.Idle;
                for (int i = 0; i < minis.Count; i++)
                {
                    minis[i].State = PetState.Orbiting;
                    minis[i].OrbitAngle = (Math.PI * 2.0 * i) / Math.Max(1, minis.Count);
                    minis[i].TriggerSquash(0.88, 1.15);
                }
                _world.SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 24, "Quỹ đạo!", Color.FromRgb(115, 92, 200));
                _world.Sound.PlayRecall();
                break;

            case FormationMode.BowlingGame:
                SetupBowlingGame(minis);
                break;

            case FormationMode.PeekSquad:
                MainCat.State = PetState.Idle;
                double spacing = Math.Min(110, (_world.StageWidth - 180) / Math.Max(1, minis.Count));
                double startX = Math.Max(90, (_world.StageWidth - spacing * (minis.Count - 1)) * 0.5);
                for (int i = 0; i < minis.Count; i++)
                {
                    minis[i].State = PetState.Peeking;
                    minis[i].X = startX + i * spacing;
                    minis[i].Y = _world.GetFloorYAt(minis[i].X, MainCat.CenterY);
                    minis[i].StateTimer = 18.0;
                }
                _world.SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 18, "Trốn tìm!", Color.FromRgb(70, 145, 115));
                _world.Sound.PlayPoke();
                break;

            case FormationMode.MegaMerged:
                MainCat.State = PetState.Idle;
                MainCat.Y = _world.GetFloorYAt(MainCat.X, MainCat.CenterY);
                MainCat.TriggerSquash(1.38, 0.72);
                MainCat.HappyTimer = 2.0;
                foreach (var m in minis)
                {
                    m.State = PetState.Merged;
                    m.X = MainCat.X;
                    m.Y = MainCat.Y;
                }
                _world.SpawnBurst(MainCat.X, MainCat.CenterY, ParticleKind.Sparkle, 16, Color.FromRgb(255, 204, 88));
                _world.SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 40, "Hợp thể khổng lồ!", Color.FromRgb(220, 88, 110));
                _world.Sound.PlayStrike();
                break;
        }

        _world.NotifyStateChanged();
    }

    private void SetupBowlingGame(List<PetEntity> minis)
    {
        // Set up Bowling right on the monitor where MainCat currently is!
        var band = _world.GetMonitorBandAt(MainCat.X, MainCat.CenterY);
        double bandW = Math.Max(420, band.Right - band.Left);

        MainCat.State = PetState.Idle;
        MainCat.X = Math.Clamp(band.Left + bandW * 0.24, band.Left + 100, band.Right - 340);
        MainCat.Y = band.FloorY;
        MainCat.Vx = 0;
        MainCat.Vy = 0;
        MainCat.RotationDeg = 0;
        MainCat.AngularVelDeg = 0;
        MainCat.Facing = 1.0;

        double pinBaseX = Math.Clamp(band.Left + bandW * 0.74, MainCat.X + 260, band.Right - 95);
        BowlingPinsTotal = minis.Count;
        BowlingPinsKnocked = 0;

        // Exact circle-packed equilateral triangle pyramid (pins rest tangentially on the two below!)
        double d = minis.Count > 0 ? minis[0].CollisionRadius * 2.02 : 34.0;
        double tierDy = d * 0.8660254; // sqrt(3)/2 for exact tangent packing
        int[] rowCounts = { 3, 2, 1, 3, 2, 1 };
        int placed = 0;
        int tier = 0;
        while (placed < minis.Count)
        {
            int cols = tier < rowCounts.Length ? rowCounts[tier] : 2;
            int countInTier = Math.Min(cols, minis.Count - placed);
            double tierWidth = (countInTier - 1) * d;
            for (int c = 0; c < countInTier; c++)
            {
                var pin = minis[placed++];
                pin.State = PetState.BowlingPin;
                pin.BowlingKnocked = false;
                pin.X = Math.Clamp(pinBaseX - tierWidth * 0.5 + c * d, band.Left + 80, band.Right - 45);
                pin.Y = band.FloorY - tier * tierDy;
                pin.Vx = 0;
                pin.Vy = 0;
                pin.RotationDeg = 0;
                pin.AngularVelDeg = 0;
                pin.Facing = -1.0;
                pin.TriggerSquash(0.90, 1.12);
            }
            tier++;
        }

        _world.SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 26, "Kéo Tiểu Hắc để bắn Bowling!", Color.FromRgb(215, 72, 92));
        _world.Sound.PlayRecall();
    }

    public void Nap()
    {
        CurrentFormation = FormationMode.FreeRoam;
        _world.SlingshotModeArmed = false;
        foreach (var pet in _pets)
        {
            pet.State = PetState.Sleeping;
            pet.Vx = 0;
            pet.Vy = 0;
            pet.RotationDeg = 0;
            pet.AngularVelDeg = 0;
            pet.Y = _world.GetFloorYAt(pet.X, pet.CenterY);
            pet.StateTimer = 14.0 + _rng.NextDouble() * 8.0;
            pet.TriggerSquash(1.16, 0.84);
        }
        _world.SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 18, "Ngủ trưa zZz...", Color.FromRgb(105, 118, 185));
        _world.NotifyStateChanged();
    }

    public void Recall(Point? focusPoint)
    {
        _world.SlingshotModeArmed = false;
        double targetX = focusPoint.HasValue
            ? Math.Clamp(focusPoint.Value.X, 90, _world.StageWidth - 90)
            : Math.Clamp(MainCat.X, 90, _world.StageWidth - 90);

        if (CurrentFormation == FormationMode.MegaMerged)
        {
            MainCat.TargetVisualScale = 1.0;
            CurrentFormation = FormationMode.FreeRoam;
        }

        MainCat.State = PetState.Recalling;
        MainCat.StateTimer = 0.7;
        MainCat.Vx = (targetX - MainCat.X) * 3.2;
        MainCat.Vy = -220;
        MainCat.RotationDeg = 0;
        MainCat.AngularVelDeg = 0;
        MainCat.HappyTimer = 1.4;
        MainCat.TriggerSquash(0.85, 1.20);

        int idx = 0;
        foreach (var blob in _pets.Where(p => p.Kind == PetKind.MiniBlob))
        {
            if (blob.State == PetState.Merged)
            {
                blob.X = MainCat.X;
                blob.Y = MainCat.CenterY;
            }
            blob.State = PetState.Recalling;
            blob.StackIndex = idx++;
            blob.BowlingKnocked = false;
            blob.RotationDeg = 0;
            blob.AngularVelDeg = 0;
            blob.HappyTimer = 1.4;
            blob.TriggerSquash(0.82, 1.24);
        }

        CurrentFormation = FormationMode.FreeRoam;
        double floorY = _world.GetFloorYAt(targetX, MainCat.CenterY);
        _world.SpawnBurst(targetX, floorY - 45, ParticleKind.Heart, 6, Color.FromRgb(255, 115, 148));
        _world.SpawnFloatingText(targetX, floorY - 105, "Về đây nào!", Color.FromRgb(56, 152, 108));
        _world.Sound.PlayRecall();
        _world.NotifyStateChanged();
    }

    public void CountKnockedPin(PetEntity pin)
    {
        pin.BowlingKnocked = true;
        BowlingPinsKnocked++;
        _world.SpawnBurst(pin.X, pin.CenterY, ParticleKind.HitStar, 6, Color.FromRgb(255, 206, 74));

        if (BowlingPinsKnocked >= BowlingPinsTotal && !_strikeAnnounced)
        {
            _strikeAnnounced = true;
            _world.SpawnBurst(pin.X, pin.CenterY - 40, ParticleKind.Sparkle, 20, Color.FromRgb(255, 118, 138));
            double floorY = _world.GetFloorYAt(pin.X, pin.CenterY);
            _world.SpawnFloatingText(pin.X, floorY - 140, "STRIKE!! TUYỆT ĐỈNH!", Color.FromRgb(225, 68, 92));
            _world.Sound.PlayStrike();
        }
    }

    public void ReindexStack()
    {
        int idx = 0;
        foreach (var b in _pets.Where(p => p.Kind == PetKind.MiniBlob && p.State == PetState.Stacked).OrderBy(p => p.StackIndex))
        {
            b.StackIndex = idx++;
        }
    }

    // True when the formation moves this pet, so that nothing else does.
    public bool TryStep(PetEntity pet, double dt)
    {
        switch (pet.State)
        {
            case PetState.Stacked:
                StepStackedBlob(pet, dt);
                return true;
            case PetState.Parade:
                StepParadeBlob(pet, dt);
                return true;
            case PetState.Orbiting:
                StepOrbitingBlob(pet, dt);
                return true;
            case PetState.Recalling:
                StepRecallingPet(pet, dt);
                return true;
            default:
                return false;
        }
    }

    private void StepStackedBlob(PetEntity blob, double dt)
    {
        if (blob.StackIndex < 0)
        {
            blob.State = PetState.Idle;
            return;
        }

        PetEntity? below = blob.StackIndex == 0
            ? MainCat
            : _pets.FirstOrDefault(p =>
                p.Kind == PetKind.MiniBlob && p.State == PetState.Stacked && p.StackIndex == blob.StackIndex - 1);

        if (below == null || below.State == PetState.Flying)
        {
            blob.State = PetState.Flying;
            blob.StackIndex = -1;
            return;
        }

        double swayInput = (below.X - blob.X) * 0.45
            + Math.Sin(_world.Time * 2.4 + blob.StackIndex * 0.55) * (1.2 + blob.StackIndex * 0.42);
        double swayAccel = (swayInput - blob.StackSwayX) * 58.0 - blob.StackSwayVelX * 7.8;
        blob.StackSwayVelX += swayAccel * dt;
        blob.StackSwayX = Math.Clamp(blob.StackSwayX + blob.StackSwayVelX * dt, -14.0, 14.0);

        double targetX = below.X + blob.StackSwayX * 0.25;
        double targetY = below.Kind == PetKind.MainCat
            ? below.HeadTopY + 5.0
            : below.Y - below.EffectiveRadius * 1.48;

        blob.X += (targetX - blob.X) * Math.Min(1.0, dt * 18.0);
        blob.Y += (targetY - blob.Y) * Math.Min(1.0, dt * 18.0);
        blob.RotationDeg = Math.Clamp(blob.StackSwayX * 1.15, -14, 14);
        blob.Facing = MainCat.Facing;
    }

    private void StepParadeBlob(PetEntity blob, double dt)
    {
        double spacing = 46.0;
        double targetX = MainCat.X - MainCat.Facing * (58.0 + blob.StackIndex * spacing);
        targetX = Math.Clamp(targetX, 32, _world.StageWidth - 32);

        double dx = targetX - blob.X;
        blob.Vx = Math.Clamp(dx * 4.2, -210, 210);
        blob.X += blob.Vx * dt;
        blob.Y += (_world.GetFloorYAt(blob.X, MainCat.CenterY) - blob.Y) * Math.Min(1.0, dt * 12.0);
        blob.Facing = Math.Abs(blob.Vx) > 8 ? Math.Sign(blob.Vx) : MainCat.Facing;

        if (Math.Abs(blob.Vx) > 16)
        {
            blob.WalkPhase += dt * 11.0;
            blob.RotationDeg = Math.Sin(blob.WalkPhase) * 6.0;
        }
        else
        {
            blob.RotationDeg *= Math.Pow(0.05, dt);
        }
    }

    private void StepOrbitingBlob(PetEntity blob, double dt)
    {
        blob.OrbitAngle += dt * 1.9;
        double orbitRx = 86.0 * MainCat.VisualScale;
        double orbitRy = 42.0 * MainCat.VisualScale;
        double centerX = MainCat.X;
        double centerY = MainCat.CenterY - 24.0;

        double targetX = Math.Clamp(centerX + Math.Cos(blob.OrbitAngle) * orbitRx, 26, _world.StageWidth - 26);
        double floorY = _world.GetFloorYAt(targetX, MainCat.CenterY);
        double targetY = Math.Clamp(centerY + Math.Sin(blob.OrbitAngle) * orbitRy, 40, floorY);

        blob.X += (targetX - blob.X) * Math.Min(1.0, dt * 10.0);
        blob.Y += (targetY - blob.Y) * Math.Min(1.0, dt * 10.0);
        blob.RotationDeg = Math.Sin(blob.OrbitAngle * 2.0) * 10.0;
    }

    private void StepRecallingPet(PetEntity pet, double dt)
    {
        if (pet.Kind == PetKind.MainCat)
        {
            pet.State = PetState.Flying;
            return;
        }

        double offset = (pet.StackIndex - (_world.MiniBlobCount - 1) * 0.5) * 44.0;
        double targetX = Math.Clamp(MainCat.X + offset, 36, _world.StageWidth - 36);
        double targetY = _world.GetFloorYAt(targetX, MainCat.CenterY);

        double dx = targetX - pet.X;
        double dy = targetY - pet.Y;
        pet.X += dx * Math.Min(1.0, dt * 8.5);
        pet.Y += dy * Math.Min(1.0, dt * 8.5) - Math.Sin(Math.Min(1.0, Math.Abs(dx) / 140.0) * Math.PI) * 180 * dt;
        pet.Facing = dx >= 0 ? 1 : -1;

        if (Math.Abs(dx) < 8 && Math.Abs(pet.Y - targetY) < 8)
        {
            pet.Y = targetY;
            pet.State = PetState.Idle;
            pet.StateTimer = 2.0 + _rng.NextDouble() * 3.0;
            pet.TriggerSquash(1.20, 0.82);
        }
    }
}
