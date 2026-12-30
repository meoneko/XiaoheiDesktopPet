using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using XiaoheiDesktopPet.Audio;
using XiaoheiDesktopPet.Contracts;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;

namespace XiaoheiDesktopPet.Tests;

/// <summary>
/// Plays a fixed script against a world with fixed chances, and reports every frame of it.
/// </summary>
internal sealed class PetScenario
{
    private const int Seed = 20261230;
    private const double Frame = 1.0 / 60.0;

    private static readonly Dictionary<string, Action<PetScenario>> Scripts = new()
    {
        ["roam"] = Roam,
        ["bowling"] = Bowling,
        ["topple"] = Topple,
        ["pointer"] = Pointer,
        ["formations"] = Formations,
        ["nap-and-keys"] = NapAndKeys,
        ["two-monitors"] = TwoMonitors
    };

    private readonly SoundRig _rig = new();
    private readonly Action<PetScenario> _onFrame;

    public static IEnumerable<string> Names => Scripts.Keys;

    public PetWorld World { get; }
    public int Frames { get; private set; }
    public int StateChanges { get; private set; }
    public IReadOnlyList<short> Samples => _rig.Output.Written;

    private PetEntity Cat => World.MainCat;
    private PetEntity FirstBlob => World.Pets.First(pet => pet.Kind == PetKind.MiniBlob);

    private PetScenario(Action<PetScenario> onFrame)
    {
        _onFrame = onFrame;
        World = new PetWorld(TestSkins.Create(), random: new Random(Seed)) { Sound = _rig.Sound };
        World.StateChanged += () => StateChanges++;
        World.UpdateStageBounds(1600, 900, 860);
    }

    public static void Play(string name, Action<PetScenario> onFrame) => Scripts[name](new PetScenario(onFrame));

    public string Describe()
    {
        string pets = string.Join(" | ", World.Pets.Select(pet => Text($"{pet.State} {pet.X:F2},{pet.Y:F2} {pet.RotationDeg:F2}")));
        double drift = World.Particles.Sum(particle => particle.X + particle.Y);
        string aim = string.Empty;
        if (World.IsSlingshotAiming)
        {
            PetWorld.SlingshotTrajectoryResult preview = World.GetSlingshotTrajectoryPreview();
            Point impact = preview.ImpactPoint ?? new Point();
            aim = Text($" aim {preview.Dots.Count} {impact.X:F2},{impact.Y:F2} {preview.HitPet} {preview.PowerFraction:F3}");
        }

        return Text($"{Frames} {World.CurrentFormation} knocked {World.BowlingPinsKnocked}/{World.BowlingPinsTotal}")
            + Text($" changes {StateChanges} particles {World.Particles.Count} {drift:F2}")
            + Text($" heard {Samples.Count(sample => sample != 0)}{aim}: {pets}");
    }

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private void Run(double seconds, Action? eachFrame = null)
    {
        int count = (int)Math.Round(seconds / Frame);
        for (int frame = 0; frame < count; frame++)
        {
            eachFrame?.Invoke();
            World.Step(Frame);
            _rig.Player.Pump();
            _rig.Output.FinishBlocks();
            Frames++;
            _onFrame(this);
        }
    }

    private void Drag(PetEntity pet, Vector path, double seconds, bool shiftHeld)
    {
        var from = new Point(pet.X, pet.CenterY);
        World.BeginPointerInteraction(pet, from, shiftHeld);
        // An aimed pet jumps up to the fork, and the pull is measured from there.
        Point start = World.IsSlingshotAiming ? World.SlingshotAnchor : from;
        double spent = 0;
        Run(seconds, () =>
        {
            spent += Frame;
            World.UpdatePointerInteraction(start + (path * Math.Min(1.0, spent / seconds)), Frame);
        });
    }

    private void Throw(PetEntity pet, Vector path, double seconds, bool shiftHeld)
    {
        Drag(pet, path, seconds, shiftHeld);
        World.EndPointerInteraction(wasClickWithoutDrag: false);
    }

    private static void Roam(PetScenario scenario)
    {
        scenario.World.SetFormation(FormationMode.FreeRoam);
        scenario.World.CursorPos = new Point(400, 300);
        scenario.Run(60);
    }

    private static void Bowling(PetScenario scenario)
    {
        scenario.World.SetFormation(FormationMode.BowlingGame);
        scenario.Run(1);
        for (int shot = 0; shot < 3; shot++)
        {
            scenario.Throw(scenario.Cat, new Vector(-130, 30 + (shot * 10)), 0.5, shiftHeld: false);
            scenario.Run(4);
        }

        scenario.World.SetFormation(FormationMode.BowlingGame);
        scenario.Throw(scenario.Cat, new Vector(-140, 20), 0.5, shiftHeld: false);
        scenario.Run(4);
    }

    private static void Topple(PetScenario scenario)
    {
        scenario.World.SetFormation(FormationMode.TowerStack);
        scenario.Run(2);
        PetEntity blob = scenario.FirstBlob;
        scenario.Throw(blob, new Vector(-420, 0), 0.8, shiftHeld: false);
        scenario.Run(3);
        scenario.World.ToggleSlingshotMode();
        scenario.Throw(blob, new Vector(-120, 40), 0.5, shiftHeld: false);
        scenario.Run(5);
    }

    private static void Pointer(PetScenario scenario)
    {
        PetWorld world = scenario.World;
        scenario.Throw(scenario.Cat, new Vector(-300, -400), 0.3, shiftHeld: false);
        scenario.Run(4);
        scenario.Throw(scenario.Cat, new Vector(5, 0), 1.0, shiftHeld: false);
        scenario.Run(0.5);
        scenario.Drag(scenario.Cat, new Vector(-60, 60), 0.4, shiftHeld: true);
        world.CancelPointerInteraction();
        scenario.Run(0.5);
        scenario.Throw(scenario.Cat, new Vector(-6, 4), 0.2, shiftHeld: true);
        scenario.Run(0.5);
        scenario.Drag(scenario.FirstBlob, new Vector(80, -200), 0.4, shiftHeld: false);
        world.CancelPointerInteraction();
        scenario.Run(2);
        world.BeginPointerInteraction(scenario.Cat, new Point(scenario.Cat.X, scenario.Cat.CenterY), shiftHeld: false);
        world.EndPointerInteraction(wasClickWithoutDrag: true);
        scenario.Run(1);
        scenario.Throw(scenario.Cat, new Vector(-20, 139), 0.5, shiftHeld: true);
        scenario.Run(4);
    }

    private static void Formations(PetScenario scenario)
    {
        PetWorld world = scenario.World;
        foreach (FormationMode mode in Enum.GetValues<FormationMode>())
        {
            world.SetFormation(mode);
            scenario.Run(3);
        }

        world.NextSkin();
        world.RecallAll(new Point(500, 100));
        scenario.Run(3);
        world.SetFormation(FormationMode.MegaMerged);
        world.SetFormation(FormationMode.OrbitRing);
        world.SetMiniBlobCount(12);
        scenario.Run(2);
        world.SetMiniBlobCount(3);
        world.RecallAll();
        scenario.Run(3);
    }

    private static void NapAndKeys(PetScenario scenario)
    {
        // A key tap has a random pitch of its own.
        SoundSynthesizer sound = scenario.World.Sound;
        sound.Apply(new PetSettings { TypingSound = new SoundLevel(0, true) });
        scenario.World.TriggerNapTime();
        scenario.Run(16);
        for (int key = 0; key < 20; key++)
        {
            scenario.World.OnGlobalKeyPressed(isDeskTyping: key % 5 == 4);
            scenario.Run(0.1);
        }

        scenario.Run(8);
    }

    private static void TwoMonitors(PetScenario scenario)
    {
        PetWorld world = scenario.World;
        world.UpdateStageBounds(3200, 1200, 1100, new[]
        {
            new MonitorFloorBand(0, 1600, 200, 1100, true),
            new MonitorFloorBand(1600, 3200, 0, 860, false)
        });
        world.SetWalkSheetConfigProvider(_ => new WalkSheetConfig
        {
            FrameCount = 12, Fps = 12, FrameWidth = 220, FrameHeight = 180, StrideWidthRatio = 0.48
        });
        world.SetFormation(FormationMode.ParadeLine);
        scenario.Run(6);
        scenario.Throw(scenario.Cat, new Vector(-135, 35), 0.5, shiftHeld: true);
        scenario.Run(5);
        world.SetFormation(FormationMode.FreeRoam);
        scenario.Run(12);
    }
}
