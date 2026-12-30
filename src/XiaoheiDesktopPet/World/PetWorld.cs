using XiaoheiDesktopPet.Audio;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Contracts;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;

namespace XiaoheiDesktopPet.World;

/// <summary>
/// The desktop pet troupe and its stage, stepped 60 times a second. It keeps the pets, their moods and
/// what they do on their own, and is the only way in to its parts: <see cref="PetFormations"/>,
/// <see cref="PointerInteraction"/>, <see cref="PetPhysics"/> and <see cref="ParticleField"/>.
/// </summary>
public sealed class PetWorld
{
    public const double Gravity = 1480.0;
    public const double AirDrag = 0.22;           // Subtle linear air drag per second
    public const double MaxSlingshotPull = 140.0;
    public const double SlingshotForkHeight = 115.0;
    public const double SlingshotPowerBowling = 11.0;
    public const double SlingshotPowerFree = 14.8;

    public readonly record struct SlingshotTrajectoryResult(
        List<Point> Dots,
        Point? ImpactPoint,
        bool HitPet,
        double PowerFraction);

    private readonly Random _rng;
    private readonly TaskbarWalkController _walkController;
    private readonly List<PetEntity> _pets = new();
    private readonly ParticleField _particles;
    private readonly PetFormations _formations;
    private readonly PointerInteraction _pointer;
    private readonly PetPhysics _physics;
    private Func<string, WalkSheetConfig?> _walkSheetConfigProvider;

    private int _nextPetId = 1;
    private double _lastKeyReactTime;

    public IReadOnlyList<PetEntity> Pets => _pets;
    public IReadOnlyList<Particle> Particles => _particles.Particles;
    public PetEntity MainCat { get; private set; } = null!;

    public SoundSynthesizer Sound { get; init; } = new();

    // Stage dimensions in WPF DIPs
    public double StageWidth { get; private set; } = 1280;
    public double StageHeight { get; private set; } = 720;
    public double FloorY { get; private set; } = 680;
    private IReadOnlyList<MonitorFloorBand> _monitorBands = Array.Empty<MonitorFloorBand>();

    // Appearance & configuration
    public int CurrentSkinIndex { get; internal set; }
    public CharacterSkinRegistry SkinRegistry { get; }
    public PetSkin CurrentSkin => SkinRegistry.GetSkinAt(CurrentSkinIndex);
    public FormationMode CurrentFormation => _formations.CurrentFormation;
    public int MiniBlobCount => _pets.Count(p => p.Kind == PetKind.MiniBlob);

    // Interactive state
    public Point CursorPos { get; set; }
    public bool IsEyeCovered { get; set; }
    public bool SlingshotModeArmed { get; set; }
    public PetEntity? ActivePet => _pointer.ActivePet;
    public bool IsSlingshotAiming => _pointer.IsSlingshotAiming;
    public Point SlingshotAnchor => _pointer.SlingshotAnchor;
    public Point DragOffset => _pointer.DragOffset;
    public double SlingshotPowerFraction => _pointer.PowerFraction;

    // Bowling stats
    public int BowlingPinsTotal => _formations.BowlingPinsTotal;
    public int BowlingPinsKnocked => _formations.BowlingPinsKnocked;

    // Seconds this world has run, for the parts that share its clock.
    internal double Time { get; private set; }

    public event Action? StateChanged;

    public PetWorld(CharacterSkinRegistry skins, int miniCount = PetSettings.DefaultMiniCount, Random? random = null)
    {
        _rng = random ?? new Random();
        SkinRegistry = skins;
        _particles = new ParticleField(_rng);
        _formations = new PetFormations(this, _pets, _rng);
        _pointer = new PointerInteraction(this, _pets, _formations);
        _physics = new PetPhysics(this, _pets, _pointer, _formations, _rng);
        _walkController = new TaskbarWalkController(_rng);
        _walkSheetConfigProvider = skinId => skins.GetPack(skinId)?.Animation?.WalkSheet;
        InitializeEntities(miniCount);
    }

    public void SetWalkSheetConfigProvider(Func<string, WalkSheetConfig?> provider) => _walkSheetConfigProvider = provider;

    public MonitorFloorBand GetMonitorBandAt(double x, double y) => _monitorBands.Count == 0
        ? new MonitorFloorBand(0, StageWidth, 0, FloorY, true)
        : MonitorFloors.At(_monitorBands, x, y);

    // y is the middle of a body, which stays above its floor even when a fast fall takes the feet through it.
    public double GetFloorYAt(double x, double y) => GetMonitorBandAt(x, y).FloorY;

    public void UpdateStageBounds(double width, double height, double floorY, IReadOnlyList<MonitorFloorBand>? monitorBands = null)
    {
        bool firstResize = Math.Abs(StageWidth - 1280) < 0.1 && Math.Abs(width - 1280) > 1.0;
        StageWidth = Math.Max(320, width);
        StageHeight = Math.Max(240, height);
        FloorY = Math.Clamp(floorY, 120, StageHeight);
        _monitorBands = monitorBands is { Count: > 0 }
            ? monitorBands
            : new[] { new MonitorFloorBand(0, StageWidth, 0, FloorY, true) };

        if (firstResize && MainCat != null)
        {
            // Spawn on the primary monitor so the user sees Xiaohei immediately, free to roam across all screens!
            var primary = _monitorBands.FirstOrDefault(b => b.IsPrimary);
            if (primary.Right <= primary.Left)
                primary = _monitorBands[0];

            MainCat.X = primary.Left + (primary.Right - primary.Left) * 0.78;
            MainCat.Y = primary.FloorY;
            _formations.ArrangeShowcase();
        }
        else
        {
            foreach (var pet in _pets)
            {
                double r = pet.CollisionRadius;
                pet.X = Math.Clamp(pet.X, r, StageWidth - r);
                double localFloor = GetFloorYAt(pet.X, pet.CenterY);
                if (pet.Y > localFloor)
                    pet.Y = localFloor;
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

        _formations.ArrangeShowcase();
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

    public void SetMiniBlobCount(int targetCount)
    {
        targetCount = Math.Clamp(targetCount, PetSettings.MinMiniCount, PetSettings.MaxMiniCount);
        var minis = _pets.Where(p => p.Kind == PetKind.MiniBlob).ToList();

        while (minis.Count < targetCount)
        {
            double floorY = GetFloorYAt(MainCat.X, MainCat.CenterY);
            var blob = CreateMiniBlob(MainCat.X + (_rng.NextDouble() - 0.5) * 160, floorY - 40, _nextPetId);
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
        CurrentSkinIndex = SkinRegistry.NormalizeSkinIndex(index);

        foreach (var pet in _pets)
        {
            pet.TriggerSquash(1.22, 0.80);
            pet.HappyTimer = 1.0;
        }
        SpawnBurst(MainCat.X, MainCat.CenterY, ParticleKind.Sparkle, 10, CurrentSkin.InnerEarColor);
        SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 16, CurrentSkin.Name, Color.FromRgb(85, 72, 130));
        Sound.PlayPoke();
        StateChanged?.Invoke();
    }

    public void NextSkin() => SelectSkin(CurrentSkinIndex + 1);

    public void SetFormation(FormationMode mode) => _formations.Set(mode);

    public void TriggerNapTime() => _formations.Nap();

    public void RecallAll(Point? focusPoint = null) => _formations.Recall(focusPoint);

    public void BeginPointerInteraction(PetEntity pet, Point mousePos, bool shiftHeld)
        => _pointer.Begin(pet, mousePos, shiftHeld);

    public void UpdatePointerInteraction(Point mousePos, double dt) => _pointer.Update(mousePos);

    public void CancelPointerInteraction() => _pointer.Cancel();

    public bool EndPointerInteraction(bool wasClickWithoutDrag) => _pointer.End(wasClickWithoutDrag);

    public SlingshotTrajectoryResult GetSlingshotTrajectoryPreview(int maxDots = 40) => _pointer.PreviewTrajectory(maxDots);

    public void SpawnBurst(double x, double y, ParticleKind kind, int count, Color color)
        => _particles.SpawnBurst(x, y, kind, count, color);

    public void SpawnFloatingText(double x, double y, string text, Color color)
        => _particles.SpawnFloatingText(x, y, text, color, StageWidth);

    internal void NotifyStateChanged() => StateChanged?.Invoke();

    public void ToggleSlingshotMode()
    {
        SlingshotModeArmed = !SlingshotModeArmed;
        if (SlingshotModeArmed)
        {
            SpawnFloatingText(MainCat.X, MainCat.HeadTopY - 22, "Kéo pet bất kỳ để bắn!", Color.FromRgb(220, 76, 98));
            Sound.PlayPoke();
        }
        StateChanged?.Invoke();
    }

    public void OnGlobalKeyPressed(bool isDeskTyping = false)
    {
        if (Time - _lastKeyReactTime < 0.045)
            return;
        _lastKeyReactTime = Time;

        if (isDeskTyping)
        {
            Sound.PlayKeyTap();
            return;
        }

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

        _particles.SpawnKeyPop(MainCat);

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

    public void PokePet(PetEntity pet)
    {
        if (pet.State == PetState.Sleeping)
            pet.State = PetState.Idle;

        pet.HappyTimer = 1.25;
        pet.TriggerSquash(1.26, 0.76);
        SpawnBurst(pet.X, pet.HeadTopY - 4, ParticleKind.Heart, 4, Color.FromRgb(255, 120, 152));
        Sound.PlayPoke();
    }

    public void Step(double dt)
    {
        dt = Math.Clamp(dt, 0.001, 0.04);
        Time += dt;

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

            if (_formations.TryStep(pet, dt))
                continue;

            switch (pet.State)
            {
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

        // 3. Bodies in flight, then the particles
        _physics.Step(dt);
        _physics.Settle();
        _particles.Step(dt, Time);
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

        // Drive the rig pose & smooth state blending
        pet.RigPose.Update(pet, dt, Time);
    }

    private void UpdatePeekingPet(PetEntity pet, double dt)
    {
        pet.Y = GetFloorYAt(pet.X, pet.CenterY);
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
        pet.Y += (GetFloorYAt(pet.X, pet.CenterY) - pet.Y) * Math.Min(1.0, dt * 10.0);
        pet.PeekProgress *= Math.Pow(0.05, dt);
        pet.StateTimer -= dt;

        double breath = Math.Sin(Time * 2.2 + pet.Id) * 0.045;
        pet.ScaleX = 1.08 + breath;
        pet.ScaleY = 0.90 - breath;

        if (_rng.NextDouble() < dt * 0.65)
        {
            _particles.SpawnSleepZ(pet);
        }

        if (pet.StateTimer <= 0)
        {
            pet.State = PetState.Idle;
            pet.StateTimer = 3.0 + _rng.NextDouble() * 4.0;
            pet.TriggerSquash(0.86, 1.18);
        }
    }

    private WalkSheetConfig? GetWalkSheetConfigFor(PetEntity pet)
    {
        return pet.Kind == PetKind.MainCat ? _walkSheetConfigProvider(CurrentSkin.Id) : null;
    }

    private void UpdateAutonomousTaskbarPet(PetEntity pet, double dt)
    {
        _walkController.UpdateAutonomousTaskbarPet(
            pet,
            dt,
            StageWidth,
            x => GetFloorYAt(x, pet.CenterY),
            GetWalkSheetConfigFor(pet),
            ChooseNextIdleAction);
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
            _walkController.BeginWalk(pet, StageWidth, GetWalkSheetConfigFor(pet));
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
        else if (roll < 0.94 && pet.TypingPoseSeconds <= 0)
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
}
