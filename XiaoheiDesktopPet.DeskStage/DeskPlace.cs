namespace XiaoheiDesktopPet.DeskStage;

// From the right and bottom edges of the work area to the bottom centre of the window, in units of a 100%
// screen, so that it restores on a screen of another scale or size. IsInside is false once the user has left
// the window hanging over an edge on purpose.
public sealed record DeskPlace(string Monitor, double Right, double Bottom, bool IsInside);
