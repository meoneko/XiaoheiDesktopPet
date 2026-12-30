namespace XiaoheiDesktopPet.World;

/// <summary>
/// Tracks active velocity-easing transition phases for taskbar walking.
/// </summary>
public enum WalkTransitionKind
{
    None,
    Starting,
    Stopping,
    Turning
}
