namespace XiaoheiDesktopPet.Models;

/// <summary>
/// Head, ear and tail pose with smooth exponential state blending and independent ear twitching.
/// </summary>
public sealed class PetRigPose
{
    // Smoothly blended state weights (0..1) — prevents abrupt popping between Idle / Walk / Fly / Sleep!
    public double WalkWeight { get; private set; }
    public double FlyWeight { get; private set; }
    public double SleepWeight { get; private set; }
    public double HappyWeight { get; private set; }

    // Head bone
    public double BreathScale { get; private set; }
    public double HeadTiltDeg { get; private set; }
    public double HeadBobY { get; private set; }

    // Independent Ear bones
    public double EarLeftDeg { get; private set; }
    public double EarRightDeg { get; private set; }
    private double _earTwitchTimer = 2.2;
    private double _earTwitchProgress;
    private int _earTwitchSide = 1; // -1 = left, +1 = right, 0 = both

    public double TailAngle1 { get; private set; }
    private double _tailVelocityDrag;

    private double _gaitPhase;

    public void Update(PetEntity pet, double dt, double worldTime)
    {
        if (dt <= 0)
            return;

        // 1. Target state weights
        double speed = Math.Abs(pet.Vx);
        bool isWalkingState = pet.State == PetState.Walking
                              || pet.State == PetState.Parade
                              || pet.State == PetState.Recalling
                              || (pet.State == PetState.Idle && speed > 14.0);
        bool isFlyingState = pet.State == PetState.Flying
                             || pet.State == PetState.Dragging
                             || pet.State == PetState.SlingshotAim;
        bool isSleepingState = pet.State == PetState.Sleeping;
        bool isHappyState = pet.HappyTimer > 0.05 || pet.TypingBounceTimer > 0.02;

        double targetWalk = isWalkingState && !isFlyingState && !isSleepingState ? Math.Clamp(speed / 55.0, 0.35, 1.0) : 0.0;
        double targetFly = isFlyingState ? 1.0 : 0.0;
        double targetSleep = isSleepingState ? 1.0 : 0.0;
        double targetHappy = isHappyState ? 1.0 : 0.0;

        double blendFast = 1.0 - Math.Exp(-12.0 * dt);
        double blendMed = 1.0 - Math.Exp(-8.5 * dt);

        WalkWeight += (targetWalk - WalkWeight) * blendMed;
        FlyWeight += (targetFly - FlyWeight) * blendFast;
        SleepWeight += (targetSleep - SleepWeight) * blendMed;
        HappyWeight += (targetHappy - HappyWeight) * blendFast;

        // 2. Advance procedural gait phase proportional to real movement speed!
        double gaitRate = 6.5 + Math.Clamp(speed / 28.0, 0.0, 8.5);
        _gaitPhase += dt * gaitRate * Math.Max(0.15, WalkWeight);

        // 3. Breathing
        double breathFreq = isSleepingState ? 1.8 : 2.6;
        BreathScale = Math.Sin(worldTime * breathFreq + pet.Id * 0.7) * (isSleepingState ? 0.028 : 0.018);

        // 4. Head tilt (tracks cursor + secondary motion lag during walk + nuzzles down in sleep)
        double lookXLocal = pet.Facing < 0 ? -pet.LookOffsetX : pet.LookOffsetX;
        double cursorHeadTilt = Math.Clamp(lookXLocal * 1.5, -7.5, 7.5) * (1.0 - SleepWeight);
        double walkHeadLag = Math.Sin(_gaitPhase - 0.65) * 2.5 * WalkWeight;
        double idleHeadSway = Math.Sin(worldTime * 1.4 + pet.Id) * 1.2 * (1.0 - WalkWeight) * (1.0 - SleepWeight);
        double sleepHeadNod = 10.0 * SleepWeight;

        double targetHeadTilt = cursorHeadTilt + walkHeadLag + idleHeadSway + sleepHeadNod;
        HeadTiltDeg += (targetHeadTilt - HeadTiltDeg) * blendMed;
        HeadBobY = Math.Sin(_gaitPhase * 2.0 - 0.8) * 1.6 * WalkWeight - BreathScale * 16.0;

        // 5. Independent Springy Ear Twitching!
        if (pet.TypingBounceTimer > 0.12 || pet.SurprisedTimer > 0.85)
        {
            _earTwitchProgress = 1.0;
            _earTwitchSide = 0; // Both ears perk/twitch on poke or typing
        }
        else if (_earTwitchProgress > 0)
        {
            _earTwitchProgress = Math.Max(0, _earTwitchProgress - dt * 5.2);
        }
        else
        {
            _earTwitchTimer -= dt;
            if (_earTwitchTimer <= 0)
            {
                _earTwitchProgress = 1.0;
                _earTwitchSide = ((pet.Id + (int)(worldTime * 7)) % 3) - 1; // -1, 0, or +1
                _earTwitchTimer = 2.6 + ((pet.Id * 1.37 + worldTime * 0.73) % 3.8);
            }
        }

        double twitchWave = _earTwitchProgress > 0
            ? Math.Sin(_earTwitchProgress * Math.PI * 2.0) * _earTwitchProgress * 13.0
            : 0.0;
        double flyFold = -14.0 * FlyWeight; // Ears sweep slightly back when flying fast!
        double happyPerk = 4.5 * HappyWeight;
        double walkEarBob = Math.Sin(_gaitPhase - 0.9) * 3.5 * WalkWeight;

        EarLeftDeg = flyFold + happyPerk + walkEarBob + (_earTwitchSide <= 0 ? -twitchWave : 0.0);
        EarRightDeg = -flyFold - happyPerk - walkEarBob + (_earTwitchSide >= 0 ? twitchWave : 0.0);

        // 6. Tail with velocity drag
        double targetDrag = Math.Clamp(-pet.Vx * 0.045 * pet.Facing, -22.0, 22.0);
        _tailVelocityDrag += (targetDrag - _tailVelocityDrag) * blendMed;

        double tailSpeed = 2.2 + 2.4 * WalkWeight + 3.2 * HappyWeight;
        double tailAmp = (10.0 + 9.0 * WalkWeight + 12.0 * HappyWeight) * (1.0 - 0.7 * SleepWeight);
        double t = worldTime * tailSpeed + pet.Id * 1.1;

        TailAngle1 = Math.Sin(t) * tailAmp * 0.65 + _tailVelocityDrag * 0.45;
    }
}
