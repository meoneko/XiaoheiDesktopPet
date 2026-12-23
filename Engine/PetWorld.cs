using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Engine;

/// <summary>
/// Core 60fps simulation engine for the desktop pet troupe featuring a sub-stepped
/// 2D rigid-body impulse &amp; positional-correction physics solver, mass-weighted collisions,
/// realistic bowling pyramid collapse, exact slingshot trajectory preview, and spring-wobble stacking.
/// </summary>
public sealed class PetWorld
{
    public const double Gravity = 1480.0;
    public const double AirDrag = 0.22;           // Subtle linear air drag per second
    public const double MaxSlingshotPull = 155.0;
    public const double SlingshotPower = 9.8;
    private const int PhysicsSubSteps = 4;
    private const int SolverIterations = 3;

    private readonly Random _rng = new();
    private readonly List<PetEntity> _pets = new();
    private readonly List<Particle> _particles = new();
    private readonly Queue<(Point Pos, double Time)> _dragSamples = new();

    private int _nextPetId = 1;
    private double _worldTime;
    private double _lastKeyReactTime;
    private double _lastBounceSoundTime;
    private double _lastHitSoundTime;
    private bool _bowlingStrikeAnnounced;

    public IReadOnlyList<PetEntity> Pets => _pets;
    public IReadOnlyList<Particle> Particles => _particles;
    public PetEntity MainCat { get; private set; } = null!;

    public SoundSynthesizer Sound { get; } = new();

    // Stage dimensions in WPF DIPs
    public double StageWidth { get; private set; } = 1280;
    public double StageHeight { get; private set; } = 720;
    public double FloorY { get; private set; } = 680;

    // Appearance & configuration
    public int CurrentSkinIndex { get; private set; }
    public PetSkin CurrentSkin => PetSkin.BuiltInSkins[CurrentSkinIndex];
    public FormationMode CurrentFormation { get; private set; } = FormationMode.TowerStack;
    public int MiniBlobCount => _pets.Count(p => p.Kind == PetKind.MiniBlob);

    // Interactive state
    public Point CursorPos { get; set; }
    public bool SlingshotModeArmed { get; set; }
    public PetEntity? ActivePet { get; private set; }
    public bool IsSlingshotAiming { get; private set; }
    public Point SlingshotAnchor { get; private set; }
    public Point DragOffset { get; private set; }

    // Bowling stats
    public int BowlingPinsTotal { get; private set; }
    public int BowlingPinsKnocked { get; private set; }

    public event Action? StateChanged;

    public PetWorld()
    {
        InitializeEntities(miniCount: 6);
    }

    public void UpdateStageBounds(double width, double height, double floorY)
    {
        bool firstResize = Math.Abs(StageWidth - 1280) < 0.1 && Math.Abs(width - 1280) > 1.0;
        StageWidth = Math.Max(320, width);
        StageHeight = Math.Max(240, height);
        FloorY = Math.Clamp(floorY, 120, StageHeight);

        if (firstResize && MainCat != null)
        {
            MainCat.X = StageWidth * 0.78;
            MainCat.Y = FloorY;
            ArrangeInitialShowcase();
        }
        else
        {
            foreach (var pet in _pets)
            {
                double r = pet.CollisionRadius;
                pet.X = Math.Clamp(pet.X, r, StageWidth - r);
                if (pet.Y > FloorY)
                    pet.Y = FloorY;
            }
        }
    }

    private void InitializeEntities(int miniCount)
    {
        _pets.Clear();
        _nextPetId = 1;

        MainCat = new PetEntity
        {
            Id = _nextPetId++,
            Kind = PetKind.MainCat,
            X = StageWidth * 0.78,
            Y = FloorY,
            BaseRadius = 38.0,
            Facing = -1.0,
            BlinkTimer = 2.4,
            StateTimer = 4.0,
            VariantSeed = 0
        };
        _pets.Add(MainCat);

        for (int i = 0; i < miniCount; i++)
        {
            _pets.Add(CreateMiniBlob(MainCat.X - 60 - i * 24, FloorY, i + 1));
        }

        ArrangeInitialShowcase();
    }

    private PetEntity CreateMiniBlob(double x, double y, int seed)
    {
        return new PetEntity
        {
            Id = _nextPetId++,
            Kind = PetKind.MiniBlob,
            X = Math.Clamp(x, 45, StageWidth - 45),
            Y = y,
            BaseRadius = 18.5,
            Facing = _rng.NextDouble() > 0.5 ? 1 : -1,
            BlinkTimer = 1.0 + _rng.NextDouble() * 3.5,
            StateTimer = 1.5 + _rng.NextDouble() * 4.0,
            VariantSeed = seed
        };
    }

    private void ArrangeInitialShowcase()
    {
        CurrentFormation = FormationMode.TowerStack;
        var minis = _pets.Where(p => p.Kind == PetKind.MiniBlob).ToList();

        int stackIdx = 0;
        for (int i = 0; i < minis.Count; i++)
        {
            var blob = minis[i];
            if (i == minis.Count - 1 && minis.Count >= 4)
            {
                blob.State = PetState.Peeking;
                blob.StackIndex = -1;
                blob.X = Math.Max(80, MainCat.X - 240);
                blob.Y = FloorY;
                blob.PeekProgress = 1.0;
                blob.StateTimer = 12.0;
            }
            else
            {
                blob.State = PetState.Stacked;
                blob.StackIndex = stackIdx++;
                blob.X = MainCat.X;
                blob.Y = MainCat.HeadTopY - blob.StackIndex * (blob.EffectiveRadius * 1.48);
            }
        }
    }

    public void SetMiniBlobCount(int targetCount)
    {
        targetCount = Math.Clamp(targetCount, 3, 12);
        var minis = _pets.Where(p => p.Kind == PetKind.MiniBlob).ToList();

        while (minis.Count < targetCount)
        {
            var blob = CreateMiniBlob(MainCat.X + (_rng.NextDouble() - 0.5) * 160, FloorY - 40, _nextPetId);
            blob.Vy = -260;
            blob.State = PetState.Flying;
            _pets.Add(blob);
            minis.Add(blob);
            SpawnBurst(blob.X, blob.CenterY, ParticleKind.Sparkle, 5, Color.FromRgb(255, 224, 130));
        }

        while (minis.Count > targetCount)
        {
            var last = minis[^1];
            SpawnBurst(last.X, last.CenterY, ParticleKind.Sparkle, 4, Color.FromRgb(200, 200, 220));
            _pets.Remove(last);
            minis.RemoveAt(minis.Count - 1);
        }

        if (CurrentFormation != FormationMode.FreeRoam)
            SetFormation(CurrentFormation);

        StateChanged?.Invoke();
    }

    public void SelectSkin(int index)
    {
        if (PetSkin.BuiltInSkins.Count == 0)
            return;
        CurrentSkinIndex = ((index % PetSkin.BuiltInSkins.Count) + PetSkin.BuiltInSkins.Count) % PetSkin.BuiltInSkins.Count;

        foreach (var pet in _pets)
        {
            pet.TriggerSquash(1.22, 0.80);
            pet.HappyTimer = 1.0;
        }
        SpawnBurst(MainCat.X, MainCat.CenterY, ParticleKind.Sparkle, 10, CurrentSkin.InnerEarColor);
        SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 16, $"🎨 {CurrentSkin.Name}", Color.FromRgb(85, 72, 130));
        Sound.PlayPoke();
        StateChanged?.Invoke();
    }

    public void NextSkin() => SelectSkin(CurrentSkinIndex + 1);

    public void SetFormation(FormationMode mode)
    {
        CurrentFormation = mode;
        SlingshotModeArmed = mode == FormationMode.BowlingGame;
        _bowlingStrikeAnnounced = false;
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
                Sound.PlayBounce();
                break;

            case FormationMode.TowerStack:
                MainCat.State = PetState.Idle;
                MainCat.Y = FloorY;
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
                    Sound.PlayStackPop(i);
                }
                SpawnFloatingText(MainCat.X, MainCat.HeadTopY - minis.Count * 24 - 18, "Xếp tháp!", Color.FromRgb(215, 118, 45));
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
                SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 18, "Diễu hành!", Color.FromRgb(48, 128, 195));
                Sound.PlayRecall();
                break;

            case FormationMode.OrbitRing:
                MainCat.State = PetState.Idle;
                for (int i = 0; i < minis.Count; i++)
                {
                    minis[i].State = PetState.Orbiting;
                    minis[i].OrbitAngle = (Math.PI * 2.0 * i) / Math.Max(1, minis.Count);
                    minis[i].TriggerSquash(0.88, 1.15);
                }
                SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 24, "Quỹ đạo!", Color.FromRgb(115, 92, 200));
                Sound.PlayRecall();
                break;

            case FormationMode.BowlingGame:
                SetupBowlingGame(minis);
                break;

            case FormationMode.PeekSquad:
                MainCat.State = PetState.Idle;
                double spacing = Math.Min(110, (StageWidth - 180) / Math.Max(1, minis.Count));
                double startX = Math.Max(90, (StageWidth - spacing * (minis.Count - 1)) * 0.5);
                for (int i = 0; i < minis.Count; i++)
                {
                    minis[i].State = PetState.Peeking;
                    minis[i].X = startX + i * spacing;
                    minis[i].Y = FloorY;
                    minis[i].PeekProgress = 0.0;
                    minis[i].StateTimer = 18.0;
                }
                SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 18, "Trốn tìm 👀", Color.FromRgb(70, 145, 115));
                Sound.PlayPoke();
                break;

            case FormationMode.MegaMerged:
                MainCat.State = PetState.Idle;
                MainCat.Y = FloorY;
                MainCat.TriggerSquash(1.38, 0.72);
                MainCat.HappyTimer = 2.0;
                foreach (var m in minis)
                {
                    m.State = PetState.Merged;
                    m.X = MainCat.X;
                    m.Y = MainCat.Y;
                }
                SpawnBurst(MainCat.X, MainCat.CenterY, ParticleKind.Sparkle, 16, Color.FromRgb(255, 204, 88));
                SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 40, "Hợp thể khổng lồ!", Color.FromRgb(220, 88, 110));
                Sound.PlayStrike();
                break;
        }

        StateChanged?.Invoke();
    }

    private void SetupBowlingGame(List<PetEntity> minis)
    {
        MainCat.State = PetState.Idle;
        MainCat.X = Math.Clamp(StageWidth * 0.24, 110, StageWidth - 360);
        MainCat.Y = FloorY;
        MainCat.Vx = 0;
        MainCat.Vy = 0;
        MainCat.RotationDeg = 0;
        MainCat.AngularVelDeg = 0;
        MainCat.Facing = 1.0;

        double pinBaseX = Math.Clamp(StageWidth * 0.74, MainCat.X + 260, StageWidth - 95);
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
                pin.X = Math.Clamp(pinBaseX - tierWidth * 0.5 + c * d, 90, StageWidth - 45);
                pin.Y = FloorY - tier * tierDy;
                pin.Vx = 0;
                pin.Vy = 0;
                pin.RotationDeg = 0;
                pin.AngularVelDeg = 0;
                pin.Facing = -1.0;
                pin.TriggerSquash(0.90, 1.12);
            }
            tier++;
        }

        SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 26, "🎳 Kéo Tiểu Hắc để bắn Bowling!", Color.FromRgb(215, 72, 92));
        Sound.PlayRecall();
    }

    public void TriggerNapTime()
    {
        CurrentFormation = FormationMode.FreeRoam;
        SlingshotModeArmed = false;
        foreach (var pet in _pets)
        {
            pet.State = PetState.Sleeping;
            pet.Vx = 0;
            pet.Vy = 0;
            pet.RotationDeg = 0;
            pet.AngularVelDeg = 0;
            pet.Y = FloorY;
            pet.StateTimer = 14.0 + _rng.NextDouble() * 8.0;
            pet.TriggerSquash(1.16, 0.84);
        }
        SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 18, "Ngủ trưa zZz...", Color.FromRgb(105, 118, 185));
        StateChanged?.Invoke();
    }

    public void RecallAll(Point? focusPoint = null)
    {
        SlingshotModeArmed = false;
        double targetX = focusPoint.HasValue
            ? Math.Clamp(focusPoint.Value.X, 90, StageWidth - 90)
            : Math.Clamp(MainCat.X, 90, StageWidth - 90);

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
        SpawnBurst(targetX, FloorY - 45, ParticleKind.Heart, 6, Color.FromRgb(255, 115, 148));
        SpawnFloatingText(targetX, FloorY - 105, "Về đây nào!", Color.FromRgb(56, 152, 108));
        Sound.PlayRecall();
        StateChanged?.Invoke();
    }

    public void ToggleSlingshotMode()
    {
        SlingshotModeArmed = !SlingshotModeArmed;
        if (SlingshotModeArmed)
        {
            SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 22, "🏹 Kéo pet bất kỳ để bắn!", Color.FromRgb(220, 76, 98));
            Sound.PlayPoke();
        }
        StateChanged?.Invoke();
    }

    public void OnGlobalKeyPressed(string keyLabel)
    {
        if (_worldTime - _lastKeyReactTime < 0.045)
            return;
        _lastKeyReactTime = _worldTime;

        if (MainCat.State == PetState.Sleeping)
            MainCat.State = PetState.Idle;

        MainCat.TypingBounceTimer = 0.16;
        MainCat.TriggerSquash(1.13, 0.88);
        MainCat.HappyTimer = Math.Max(MainCat.HappyTimer, 0.35);

        var minis = _pets.Where(p => p.Kind == PetKind.MiniBlob && p.State != PetState.Merged && p.State != PetState.Flying).ToList();
        if (minis.Count > 0 && _rng.NextDouble() < 0.45)
        {
            var pick = minis[_rng.Next(minis.Count)];
            pick.TriggerSquash(1.14, 0.86);
        }

        _particles.Add(new Particle
        {
            Kind = ParticleKind.KeyPop,
            X = MainCat.X + (_rng.NextDouble() - 0.5) * 44,
            Y = MainCat.HeadTopY - 6,
            Vx = (_rng.NextDouble() - 0.5) * 38,
            Vy = -65 - _rng.NextDouble() * 35,
            Life = 0.65,
            MaxLife = 0.65,
            Size = 14,
            Color = Color.FromRgb(255, 138, 165),
            Text = keyLabel
        });

        Sound.PlayKeyTap();
    }

    public PetEntity? HitTestPet(Point point)
    {
        for (int i = _pets.Count - 1; i >= 0; i--)
        {
            if (_pets[i].HitTest(point))
                return _pets[i];
        }
        return null;
    }

    public void BeginPointerInteraction(PetEntity pet, Point mousePos, bool shiftHeld)
    {
        ActivePet = pet;
        _dragSamples.Clear();
        _dragSamples.Enqueue((new Point(pet.X, pet.Y), _worldTime));

        if (pet.State == PetState.Stacked)
        {
            pet.StackIndex = -1;
            ReindexStack();
        }

        if (shiftHeld || SlingshotModeArmed)
        {
            IsSlingshotAiming = true;
            pet.State = PetState.SlingshotAim;
            SlingshotAnchor = new Point(pet.X, Math.Min(pet.Y, FloorY - 4));
            pet.Vx = 0;
            pet.Vy = 0;
            pet.AngularVelDeg = 0;
            pet.SurprisedTimer = 1.0;
            Sound.PlayBounce();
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

    public void UpdatePointerInteraction(Point mousePos, double dt)
    {
        if (ActivePet == null)
            return;

        if (IsSlingshotAiming)
        {
            // Pull relative to the pet's center at SlingshotAnchor so dragging feels centered on the pet
            double centerOffset = ActivePet.Y - ActivePet.CenterY;
            double dx = mousePos.X - SlingshotAnchor.X;
            double dy = (mousePos.Y + centerOffset) - SlingshotAnchor.Y;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist > MaxSlingshotPull)
            {
                double ratio = MaxSlingshotPull / dist;
                dx *= ratio;
                dy *= ratio;
            }

            double r = ActivePet.CollisionRadius;
            ActivePet.X = Math.Clamp(SlingshotAnchor.X + dx, r, StageWidth - r);
            ActivePet.Y = Math.Clamp(SlingshotAnchor.Y + dy, r * 2.0, FloorY);
            ActivePet.Facing = dx < 0 ? 1.0 : -1.0;

            double stretch = Math.Min(1.0, dist / MaxSlingshotPull);
            ActivePet.ScaleX = 1.0 + stretch * 0.22;
            ActivePet.ScaleY = 1.0 - stretch * 0.16;
            ActivePet.RotationDeg = Math.Atan2(-dy, -dx) * (180.0 / Math.PI) * 0.14;
        }
        else
        {
            double r = ActivePet.CollisionRadius;
            double targetX = Math.Clamp(mousePos.X + DragOffset.X, r, StageWidth - r);
            double targetY = Math.Clamp(mousePos.Y + DragOffset.Y, r * 2.0, FloorY);

            ActivePet.X = targetX;
            ActivePet.Y = targetY;

            _dragSamples.Enqueue((new Point(targetX, targetY), _worldTime));
            while (_dragSamples.Count > 2 && _worldTime - _dragSamples.Peek().Time > 0.065)
                _dragSamples.Dequeue();

            var (vx, _) = EstimateDragVelocity();
            ActivePet.RotationDeg = Math.Clamp(vx * 0.024, -26, 26);
        }
    }

    private (double Vx, double Vy) EstimateDragVelocity()
    {
        if (_dragSamples.Count < 2 || ActivePet == null)
            return (0, 0);

        var oldest = _dragSamples.Peek();
        double elapsed = _worldTime - oldest.Time;
        if (elapsed < 0.008)
            return (0, 0);

        double vx = (ActivePet.X - oldest.Pos.X) / elapsed;
        double vy = (ActivePet.Y - oldest.Pos.Y) / elapsed;
        return (Math.Clamp(vx, -1350, 1350), Math.Clamp(vy, -1350, 700));
    }

    public bool EndPointerInteraction(bool wasClickWithoutDrag)
    {
        if (ActivePet == null)
            return false;

        var pet = ActivePet;
        ActivePet = null;

        if (IsSlingshotAiming)
        {
            IsSlingshotAiming = false;
            double pullX = pet.X - SlingshotAnchor.X;
            double pullY = pet.Y - SlingshotAnchor.Y;
            double pullDist = Math.Sqrt(pullX * pullX + pullY * pullY);

            if (pullDist > 14.0)
            {
                pet.Vx = -pullX * SlingshotPower;
                pet.Vy = -pullY * SlingshotPower;
                pet.State = PetState.Flying;
                pet.AngularVelDeg = Math.Clamp((pet.Vx / Math.Max(12, pet.CollisionRadius)) * 18.0, -320, 320);
                pet.SurprisedTimer = 1.1;
                pet.TriggerSquash(0.76, 1.30);

                SpawnBurst(SlingshotAnchor.X, SlingshotAnchor.Y - 18, ParticleKind.Sparkle, 7, Color.FromRgb(255, 198, 92));
                Sound.PlayLaunch();

                if (CurrentFormation != FormationMode.BowlingGame)
                    SlingshotModeArmed = false;

                StateChanged?.Invoke();
                return true;
            }
            else
            {
                pet.X = SlingshotAnchor.X;
                pet.Y = SlingshotAnchor.Y;
                pet.State = PetState.Idle;
                pet.RotationDeg = 0;
                return false;
            }
        }

        if (wasClickWithoutDrag)
        {
            pet.State = PetState.Idle;
            pet.RotationDeg = 0;
            PokePet(pet);
            return false;
        }

        var (throwVx, throwVy) = EstimateDragVelocity();
        _dragSamples.Clear();
        pet.Vx = throwVx * 0.78;
        pet.Vy = throwVy * 0.78;

        if (Math.Abs(pet.Vx) > 65 || Math.Abs(pet.Vy) > 65 || pet.Y < FloorY - 4)
        {
            pet.State = PetState.Flying;
            pet.AngularVelDeg = Math.Clamp((pet.Vx / Math.Max(12, pet.CollisionRadius)) * 14.0, -240, 240);
        }
        else
        {
            pet.State = PetState.Idle;
            pet.Y = FloorY;
            pet.Vx = 0;
            pet.Vy = 0;
            pet.RotationDeg = 0;
            pet.TriggerSquash(1.18, 0.84);
        }

        return true;
    }

    public void PokePet(PetEntity pet)
    {
        if (pet.State == PetState.Sleeping)
            pet.State = PetState.Idle;

        pet.HappyTimer = 1.25;
        pet.TriggerSquash(1.26, 0.76);
        SpawnBurst(pet.X, pet.HeadTopY - 4, ParticleKind.Heart, 4, Color.FromRgb(255, 120, 152));
        Sound.PlayPoke();
    }

    /// <summary>
    /// Simulates the exact same symplectic Euler + air drag + wall/ceiling bounce integrator
    /// as <see cref="StepFlyingBody"/> so the dotted trajectory matches the real flight pixel-for-pixel!
    /// </summary>
    public List<Point> GetSlingshotTrajectoryPreview(int dotCount = 18)
    {
        var pts = new List<Point>(dotCount);
        if (!IsSlingshotAiming || ActivePet == null)
            return pts;

        double pullX = ActivePet.X - SlingshotAnchor.X;
        double pullY = ActivePet.Y - SlingshotAnchor.Y;
        if (pullX * pullX + pullY * pullY < 196.0)
            return pts;

        double vx = -pullX * SlingshotPower;
        double vy = -pullY * SlingshotPower;
        double x = ActivePet.X;
        double y = ActivePet.Y;
        double r = ActivePet.CollisionRadius;
        double centerOffset = ActivePet.Y - ActivePet.CenterY;
        double restitution = ActivePet.Restitution;

        const double simDt = 1.0 / 240.0; // Matches 60fps * 4 sub-steps
        const int stepsPerDot = 9;        // ~37.5ms between dots

        for (int dot = 0; dot < dotCount; dot++)
        {
            for (int s = 0; s < stepsPerDot; s++)
            {
                double drag = Math.Max(0.0, 1.0 - AirDrag * simDt);
                vx *= drag;
                vy = (vy + Gravity * simDt) * drag;
                x += vx * simDt;
                y += vy * simDt;

                if (x < r) { x = r; vx = Math.Abs(vx) * restitution; }
                else if (x > StageWidth - r) { x = StageWidth - r; vx = -Math.Abs(vx) * restitution; }

                double topLimit = r + centerOffset;
                if (y < topLimit) { y = topLimit; vy = Math.Abs(vy) * restitution; }

                if (y >= FloorY)
                {
                    pts.Add(new Point(x, FloorY - centerOffset));
                    return pts;
                }
            }

            pts.Add(new Point(x, y - centerOffset));
        }

        return pts;
    }

    public void Step(double dt)
    {
        dt = Math.Clamp(dt, 0.001, 0.04);
        _worldTime += dt;

        // 1. Update visual springs, blinks, eyes, and timers once per frame
        foreach (var pet in _pets)
        {
            UpdatePetSpringsAndExpressions(pet, dt);
        }

        // 2. Non-physics kinematic states (stacked, parade, orbit, recall, peeking, sleeping, taskbar AI)
        foreach (var pet in _pets)
        {
            if (pet == ActivePet || pet.State == PetState.Merged || pet.State == PetState.Flying || pet.State == PetState.BowlingPin)
                continue;

            switch (pet.State)
            {
                case PetState.Stacked:
                    UpdateStackedBlob(pet, dt);
                    break;
                case PetState.Parade:
                    UpdateParadeBlob(pet, dt);
                    break;
                case PetState.Orbiting:
                    UpdateOrbitingBlob(pet, dt);
                    break;
                case PetState.Recalling:
                    UpdateRecallingPet(pet, dt);
                    break;
                case PetState.Peeking:
                    UpdatePeekingPet(pet, dt);
                    break;
                case PetState.Sleeping:
                    UpdateSleepingPet(pet, dt);
                    break;
                default:
                    UpdateAutonomousTaskbarPet(pet, dt);
                    break;
            }
        }

        // 3. Sub-stepped rigid-body physics + iterative pairwise collision resolution (prevents tunneling & overlap!)
        double subDt = dt / PhysicsSubSteps;
        for (int step = 0; step < PhysicsSubSteps; step++)
        {
            // Check whether any upper-tier bowling pins lost their physical support underneath
            CheckUnsupportedBowlingPins();

            for (int i = 0; i < _pets.Count; i++)
            {
                var p = _pets[i];
                if (p == ActivePet || p.State == PetState.Merged)
                    continue;

                if (p.State == PetState.Flying)
                    StepFlyingBody(p, subDt);
                else if (p.State == PetState.BowlingPin)
                    p.RotationDeg = Math.Sin(_worldTime * 2.6 + p.Id) * 1.6;
            }

            for (int iter = 0; iter < SolverIterations; iter++)
            {
                ResolvePairwiseCollisions(isFirstIteration: iter == 0);
            }
        }

        // 4. Settle very slow flying bodies cleanly back to Idle
        foreach (var pet in _pets)
        {
            if (pet.State != PetState.Flying || pet == ActivePet)
                continue;

            bool onFloor = pet.Y >= FloorY - 0.8;
            if (onFloor && Math.Abs(pet.Vy) < 12.0 && Math.Abs(pet.Vx) < 16.0)
            {
                pet.Y = FloorY;
                pet.Vx = 0;
                pet.Vy = 0;
                pet.AngularVelDeg = 0;
                pet.RotationDeg = 0;
                pet.State = PetState.Idle;
                pet.StateTimer = 2.0 + _rng.NextDouble() * 3.0;
                pet.TriggerSquash(1.12, 0.89);
            }
        }

        // 5. Update particles
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Life -= dt;
            if (!p.IsAlive)
            {
                _particles.RemoveAt(i);
                continue;
            }

            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Rotation += p.AngularVelocity * dt;

            if (p.Kind == ParticleKind.HitStar)
                p.Vy += 420 * dt;
            else if (p.Kind == ParticleKind.SleepZ)
                p.X += Math.Sin(_worldTime * 3.0 + p.Y * 0.05) * 18 * dt;
        }
    }

    private void StepFlyingBody(PetEntity pet, double dt)
    {
        double drag = Math.Max(0.0, 1.0 - AirDrag * dt);
        pet.Vx *= drag;
        pet.Vy = (pet.Vy + Gravity * dt) * drag;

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
        else if (pet.X > StageWidth - r)
        {
            pet.X = StageWidth - r;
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
        if (pet.Y >= FloorY)
        {
            pet.Y = FloorY;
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
                    pet.Vx = 0;
                else
                    pet.Vx -= Math.Sign(pet.Vx) * frictionDecel;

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
                continue;

            // Ground-tier pins are supported by the taskbar floor
            if (pin.Y >= FloorY - 4.0)
                continue;

            // Upper-tier pins need at least one intact pin or body directly underneath supporting them
            bool hasSupport = false;
            double r = pin.CollisionRadius;
            for (int j = 0; j < _pets.Count; j++)
            {
                if (i == j) continue;
                var other = _pets[j];
                if (other.State == PetState.Merged) continue;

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
                MarkBowlingPinKnocked(pin);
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
            if (a.State == PetState.Merged || a.State == PetState.Peeking || a.State == PetState.Orbiting || a.State == PetState.Recalling)
                continue;

            for (int j = i + 1; j < _pets.Count; j++)
            {
                var b = _pets[j];
                if (b.State == PetState.Merged || b.State == PetState.Peeking || b.State == PetState.Orbiting || b.State == PetState.Recalling)
                    continue;

                // Two pets in the same intact tower stack or same resting bowling pyramid are intentionally touching
                if (a.State == PetState.Stacked && b.State == PetState.Stacked)
                    continue;
                if ((a == MainCat && b.State == PetState.Stacked) || (b == MainCat && a.State == PetState.Stacked))
                    continue;
                if (a.State == PetState.BowlingPin && b.State == PetState.BowlingPin)
                    continue;

                // Ignore active dragged/aiming pet collisions so user can position freely
                if (a == ActivePet || b == ActivePet)
                    continue;

                bool aDynamic = a.State == PetState.Flying;
                bool bDynamic = b.State == PetState.Flying;

                // Soft taskbar crowd-separation when both are non-flying (Idle/Walking) so pets don't walk straight through each other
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
                            a.X = Math.Clamp(a.X - dir * push, a.CollisionRadius, StageWidth - a.CollisionRadius);
                            b.X = Math.Clamp(b.X + dir * push, b.CollisionRadius, StageWidth - b.CollisionRadius);
                        }
                    }
                    continue;
                }

                double dx = b.X - a.X;
                double dy = b.CenterY - a.CenterY;
                double minDist = a.CollisionRadius + b.CollisionRadius;
                double distSq = dx * dx + dy * dy;

                if (distSq >= minDist * minDist)
                    continue;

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
                    continue;

                double corrMag = Math.Max(0.0, penetration - slop) / invMassSum * correctionPercent;
                double corrX = nx * corrMag;
                double corrY = ny * corrMag;

                a.X = Math.Clamp(a.X - corrX * invMassA, a.CollisionRadius, StageWidth - a.CollisionRadius);
                a.Y = Math.Min(FloorY, a.Y - corrY * invMassA);
                b.X = Math.Clamp(b.X + corrX * invMassB, b.CollisionRadius, StageWidth - b.CollisionRadius);
                b.Y = Math.Min(FloorY, b.Y + corrY * invMassB);

                // 2. Relative velocity along contact normal
                double rvx = b.Vx - a.Vx;
                double rvy = b.Vy - a.Vy;
                double velAlongNormal = rvx * nx + rvy * ny;

                // Do not apply separating impulse if already moving apart
                if (velAlongNormal > 0)
                    continue;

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
                        SpawnBurst(hitX, hitY, ParticleKind.HitStar, 4, Color.FromRgb(255, 212, 86));
                        PlayHitThrottled();
                    }
                }
            }
        }
    }

    private void WakeStruckTarget(PetEntity striker, PetEntity target)
    {
        if (striker.State != PetState.Flying)
            return;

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
            MarkBowlingPinKnocked(target);
        }
        else if (target.State == PetState.Idle || target.State == PetState.Walking || target.State == PetState.Sleeping)
        {
            target.State = PetState.Flying;
            target.SurprisedTimer = 0.85;
        }
    }

    private void MarkBowlingPinKnocked(PetEntity pin)
    {
        if (pin.BowlingKnocked)
            return;

        pin.BowlingKnocked = true;
        BowlingPinsKnocked++;
        PlayHitThrottled();
        SpawnBurst(pin.X, pin.CenterY, ParticleKind.HitStar, 6, Color.FromRgb(255, 206, 74));

        if (BowlingPinsKnocked >= BowlingPinsTotal && !_bowlingStrikeAnnounced)
        {
            _bowlingStrikeAnnounced = true;
            SpawnBurst(pin.X, pin.CenterY - 40, ParticleKind.Sparkle, 20, Color.FromRgb(255, 118, 138));
            SpawnFloatingText(StageWidth * 0.65, FloorY - 140, "🎳 STRIKE!! TUYỆT ĐỈNH!", Color.FromRgb(225, 68, 92));
            Sound.PlayStrike();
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
            SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 60, "Đổ tháp rồi!!", Color.FromRgb(230, 92, 92));
            PlayHitThrottled();
        }
    }

    private void PlayBounceThrottled()
    {
        if (_worldTime - _lastBounceSoundTime < 0.065)
            return;
        _lastBounceSoundTime = _worldTime;
        Sound.PlayBounce();
    }

    private void PlayHitThrottled()
    {
        if (_worldTime - _lastHitSoundTime < 0.055)
            return;
        _lastHitSoundTime = _worldTime;
        Sound.PlayBowlingHit();
    }

    private void UpdatePetSpringsAndExpressions(PetEntity pet, double dt)
    {
        pet.VisualScale += (pet.TargetVisualScale - pet.VisualScale) * Math.Min(1.0, dt * 8.0);

        const double stiffness = 230.0;
        const double damping = 14.5;
        if (pet.State != PetState.SlingshotAim)
        {
            double ax = (1.0 - pet.ScaleX) * stiffness - pet.ScaleVelX * damping;
            double ay = (1.0 - pet.ScaleY) * stiffness - pet.ScaleVelY * damping;
            pet.ScaleVelX += ax * dt;
            pet.ScaleVelY += ay * dt;
            pet.ScaleX = Math.Clamp(pet.ScaleX + pet.ScaleVelX * dt, 0.55, 1.55);
            pet.ScaleY = Math.Clamp(pet.ScaleY + pet.ScaleVelY * dt, 0.55, 1.55);
        }

        pet.TailPhase += dt * (pet.State == PetState.Walking ? 7.5 : 3.4);

        if (pet.HappyTimer > 0) pet.HappyTimer = Math.Max(0, pet.HappyTimer - dt);
        if (pet.SurprisedTimer > 0) pet.SurprisedTimer = Math.Max(0, pet.SurprisedTimer - dt);
        if (pet.TypingBounceTimer > 0) pet.TypingBounceTimer = Math.Max(0, pet.TypingBounceTimer - dt);

        if (pet.BlinkDuration > 0)
        {
            pet.BlinkDuration -= dt;
        }
        else
        {
            pet.BlinkTimer -= dt;
            if (pet.BlinkTimer <= 0)
            {
                pet.BlinkDuration = 0.13;
                pet.BlinkTimer = 2.4 + _rng.NextDouble() * 4.2;
            }
        }

        double dx = CursorPos.X - pet.X;
        double dy = CursorPos.Y - pet.CenterY;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        double maxOffset = pet.Kind == PetKind.MainCat ? 4.2 : 2.3;
        double targetOx = dist > 1 ? (dx / dist) * Math.Min(maxOffset, dist * 0.025) : 0;
        double targetOy = dist > 1 ? (dy / dist) * Math.Min(maxOffset * 0.85, dist * 0.025) : 0;
        pet.LookOffsetX += (targetOx - pet.LookOffsetX) * Math.Min(1.0, dt * 11.0);
        pet.LookOffsetY += (targetOy - pet.LookOffsetY) * Math.Min(1.0, dt * 11.0);
    }

    private void UpdateStackedBlob(PetEntity blob, double dt)
    {
        if (blob.StackIndex < 0)
        {
            blob.State = PetState.Idle;
            return;
        }

        PetEntity? below = blob.StackIndex == 0
            ? MainCat
            : _pets.FirstOrDefault(p => p.Kind == PetKind.MiniBlob && p.State == PetState.Stacked && p.StackIndex == blob.StackIndex - 1);

        if (below == null || below.State == PetState.Flying)
        {
            blob.State = PetState.Flying;
            blob.StackIndex = -1;
            return;
        }

        double swayInput = (below.X - blob.X) * 0.45 + Math.Sin(_worldTime * 2.4 + blob.StackIndex * 0.55) * (1.2 + blob.StackIndex * 0.42);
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

    private void UpdateParadeBlob(PetEntity blob, double dt)
    {
        double spacing = 46.0;
        double targetX = MainCat.X - MainCat.Facing * (58.0 + blob.StackIndex * spacing);
        targetX = Math.Clamp(targetX, 32, StageWidth - 32);

        double dx = targetX - blob.X;
        blob.Vx = Math.Clamp(dx * 4.2, -210, 210);
        blob.X += blob.Vx * dt;
        blob.Y += (FloorY - blob.Y) * Math.Min(1.0, dt * 12.0);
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

    private void UpdateOrbitingBlob(PetEntity blob, double dt)
    {
        blob.OrbitAngle += dt * 1.9;
        double orbitRx = 86.0 * MainCat.VisualScale;
        double orbitRy = 42.0 * MainCat.VisualScale;
        double centerX = MainCat.X;
        double centerY = MainCat.CenterY - 24.0;

        double targetX = Math.Clamp(centerX + Math.Cos(blob.OrbitAngle) * orbitRx, 26, StageWidth - 26);
        double targetY = Math.Clamp(centerY + Math.Sin(blob.OrbitAngle) * orbitRy, 40, FloorY);

        blob.X += (targetX - blob.X) * Math.Min(1.0, dt * 10.0);
        blob.Y += (targetY - blob.Y) * Math.Min(1.0, dt * 10.0);
        blob.RotationDeg = Math.Sin(blob.OrbitAngle * 2.0) * 10.0;
    }

    private void UpdateRecallingPet(PetEntity pet, double dt)
    {
        if (pet.Kind == PetKind.MainCat)
        {
            pet.State = PetState.Flying;
            return;
        }

        double offset = (pet.StackIndex - (MiniBlobCount - 1) * 0.5) * 44.0;
        double targetX = Math.Clamp(MainCat.X + offset, 36, StageWidth - 36);
        double targetY = FloorY;

        double dx = targetX - pet.X;
        double dy = targetY - pet.Y;
        pet.X += dx * Math.Min(1.0, dt * 8.5);
        pet.Y += dy * Math.Min(1.0, dt * 8.5) - Math.Sin(Math.Min(1.0, Math.Abs(dx) / 140.0) * Math.PI) * 180 * dt;
        pet.Facing = dx >= 0 ? 1 : -1;

        if (Math.Abs(dx) < 8 && Math.Abs(pet.Y - FloorY) < 8)
        {
            pet.Y = FloorY;
            pet.State = PetState.Idle;
            pet.StateTimer = 2.0 + _rng.NextDouble() * 3.0;
            pet.TriggerSquash(1.20, 0.82);
        }
    }

    private void UpdatePeekingPet(PetEntity pet, double dt)
    {
        pet.Y = FloorY;
        pet.PeekProgress += (1.0 - pet.PeekProgress) * Math.Min(1.0, dt * 6.5);
        pet.StateTimer -= dt;

        if (CurrentFormation != FormationMode.PeekSquad && pet.StateTimer <= 0)
        {
            pet.State = PetState.Idle;
            pet.StateTimer = 3.0 + _rng.NextDouble() * 4.0;
            pet.TriggerSquash(0.84, 1.22);
        }
    }

    private void UpdateSleepingPet(PetEntity pet, double dt)
    {
        pet.Y += (FloorY - pet.Y) * Math.Min(1.0, dt * 10.0);
        pet.PeekProgress *= Math.Pow(0.05, dt);
        pet.StateTimer -= dt;

        double breath = Math.Sin(_worldTime * 2.2 + pet.Id) * 0.045;
        pet.ScaleX = 1.08 + breath;
        pet.ScaleY = 0.90 - breath;

        if (_rng.NextDouble() < dt * 0.65)
        {
            _particles.Add(new Particle
            {
                Kind = ParticleKind.SleepZ,
                X = pet.X + pet.EffectiveRadius * 0.55,
                Y = pet.HeadTopY,
                Vx = 12,
                Vy = -26,
                Life = 1.6,
                MaxLife = 1.6,
                Size = 13,
                Color = Color.FromRgb(118, 138, 210),
                Text = "z"
            });
        }

        if (pet.StateTimer <= 0)
        {
            pet.State = PetState.Idle;
            pet.StateTimer = 3.0 + _rng.NextDouble() * 4.0;
            pet.TriggerSquash(0.86, 1.18);
        }
    }

    private void UpdateAutonomousTaskbarPet(PetEntity pet, double dt)
    {
        pet.PeekProgress *= Math.Pow(0.02, dt);

        if (pet.Y < FloorY - 1.0)
        {
            pet.State = PetState.Flying;
            return;
        }
        pet.Y = FloorY;

        pet.StateTimer -= dt;
        if (pet.State == PetState.Walking)
        {
            pet.X += pet.Vx * dt;
            pet.WalkPhase += dt * (pet.Kind == PetKind.MainCat ? 8.0 : 11.5);
            pet.RotationDeg = Math.Sin(pet.WalkPhase) * 4.5;

            double margin = pet.CollisionRadius + 16;
            if (pet.X < margin)
            {
                pet.X = margin;
                pet.Vx = Math.Abs(pet.Vx);
                pet.Facing = 1.0;
            }
            else if (pet.X > StageWidth - margin)
            {
                pet.X = StageWidth - margin;
                pet.Vx = -Math.Abs(pet.Vx);
                pet.Facing = -1.0;
            }

            if (pet.StateTimer <= 0)
            {
                pet.State = PetState.Idle;
                pet.Vx = 0;
                pet.RotationDeg = 0;
                pet.StateTimer = 2.0 + _rng.NextDouble() * 4.5;
            }
        }
        else
        {
            pet.RotationDeg *= Math.Pow(0.04, dt);
            if (pet.StateTimer <= 0)
            {
                ChooseNextIdleAction(pet);
            }
        }
    }

    private void ChooseNextIdleAction(PetEntity pet)
    {
        if (CurrentFormation == FormationMode.BowlingGame && pet.Kind == PetKind.MainCat)
        {
            pet.StateTimer = 4.0;
            return;
        }

        double roll = _rng.NextDouble();
        if (roll < 0.55)
        {
            pet.State = PetState.Walking;
            double dir = _rng.NextDouble() > 0.5 ? 1.0 : -1.0;
            if (pet.X < 140) dir = 1.0;
            if (pet.X > StageWidth - 140) dir = -1.0;
            pet.Facing = dir;
            double speed = pet.Kind == PetKind.MainCat ? 58 + _rng.NextDouble() * 35 : 46 + _rng.NextDouble() * 42;
            pet.Vx = dir * speed;
            pet.StateTimer = 2.2 + _rng.NextDouble() * 3.8;
        }
        else if (roll < 0.72 && pet.Kind == PetKind.MiniBlob && CurrentFormation == FormationMode.FreeRoam)
        {
            pet.State = PetState.Peeking;
            pet.StateTimer = 4.5 + _rng.NextDouble() * 5.0;
        }
        else if (roll < 0.84 && CurrentFormation == FormationMode.FreeRoam)
        {
            pet.State = PetState.Sleeping;
            pet.StateTimer = 6.0 + _rng.NextDouble() * 6.0;
        }
        else if (roll < 0.94)
        {
            pet.State = PetState.Flying;
            pet.Vy = -(220 + _rng.NextDouble() * 140);
            pet.Vx = (_rng.NextDouble() - 0.5) * 90;
            pet.TriggerSquash(0.84, 1.22);
        }
        else
        {
            pet.StateTimer = 2.0 + _rng.NextDouble() * 3.0;
        }
    }

    private void ReindexStack()
    {
        int idx = 0;
        foreach (var b in _pets.Where(p => p.Kind == PetKind.MiniBlob && p.State == PetState.Stacked).OrderBy(p => p.StackIndex))
        {
            b.StackIndex = idx++;
        }
    }

    public void SpawnBurst(double x, double y, ParticleKind kind, int count, Color color)
    {
        for (int i = 0; i < count; i++)
        {
            double angle = _rng.NextDouble() * Math.PI * 2.0;
            double speed = 55 + _rng.NextDouble() * 145;
            _particles.Add(new Particle
            {
                Kind = kind,
                X = x,
                Y = y,
                Vx = Math.Cos(angle) * speed,
                Vy = Math.Sin(angle) * speed - 65,
                Life = 0.65 + _rng.NextDouble() * 0.45,
                MaxLife = 1.1,
                Size = 7 + _rng.NextDouble() * 6,
                Rotation = _rng.NextDouble() * 360,
                AngularVelocity = (_rng.NextDouble() - 0.5) * 260,
                Color = color
            });
        }
    }

    public void SpawnFloatingText(double x, double y, string text, Color color)
    {
        _particles.Add(new Particle
        {
            Kind = ParticleKind.FloatingText,
            X = Math.Clamp(x, 120, StageWidth - 120),
            Y = Math.Max(48, y),
            Vx = 0,
            Vy = -34,
            Life = 1.65,
            MaxLife = 1.65,
            Size = 15,
            Color = color,
            Text = text
        });
    }
}
