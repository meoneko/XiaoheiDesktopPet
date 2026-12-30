namespace XiaoheiDesktopPet.Platform;

/// <summary>
/// Describes a single monitor's horizontal span and taskbar floor level in window-local DIPs.
/// Allows pets to walk, bounce, and rest cleanly on every monitor's taskbar even when monitors
/// have different resolutions or vertical offsets.
/// </summary>
public readonly record struct MonitorFloorBand(double Left, double Right, double Top, double FloorY, bool IsPrimary);
