namespace XiaoheiDesktopPet.Models;

/// <summary>
/// Distinguishes the main cat from its mini fluff-ball clones (Hei Xiu).
/// </summary>
public enum PetKind
{
    MainCat,
    MiniBlob
}

/// <summary>
/// High-level behavioral state of an individual pet.
/// </summary>
public enum PetState
{
    Idle,
    Walking,
    Peeking,       // Half-hidden peeking up from the taskbar bottom
    Sleeping,      // Curled up napping with floating zZz
    Dragging,      // Held by the user's mouse
    SlingshotAim,  // Stretched inside the slingshot waiting to launch
    Flying,        // Launched with gravity & bouncing physics
    Stacked,       // Balanced in the vertical tower on top of the main cat's head
    Parade,        // Following in a neat line behind the main cat
    Orbiting,      // Floating happily in a circle around the main cat
    BowlingPin,    // Standing ready as a bowling pin on the taskbar
    Recalling,     // Zooming back to the main cat after double-click recall
    Merged         // Temporarily absorbed into the giant mega-cat form
}

/// <summary>
/// Active group trick / formation mode.
/// </summary>
public enum FormationMode
{
    FreeRoam,      // Autonomous walking, peeking, napping on taskbar
    TowerStack,    // Classic Hei Xiu tower stacked on the main cat's head
    ParadeLine,    // Follow-the-leader squad line
    OrbitRing,     // Mini blobs orbiting around the main cat
    BowlingGame,   // Bowling mini-game setup
    PeekSquad,     // All mini blobs peeking from the taskbar edge
    MegaMerged     // All blobs merged into a giant squishy main cat
}

/// <summary>
/// Sound theme for keyboard clicks and pet interactions.
/// </summary>
public enum SoundTheme
{
    SoftPop,
    Marimba,
    CatChirp,
    Muted
}

/// <summary>
/// Visual layout style for the context-activated pet bubble menu.
/// </summary>
public enum BubbleMenuStyle
{
    NekoGlassCard,
    RadialCatWheel
}

/// <summary>
/// Describes a single monitor's horizontal span and taskbar floor level in window-local DIPs.
/// Allows pets to walk, bounce, and rest cleanly on every monitor's taskbar even when monitors
/// have different resolutions or vertical offsets.
/// </summary>
public readonly record struct MonitorFloorBand(double Left, double Right, double Top, double FloorY, bool IsPrimary);
