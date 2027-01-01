using System.Drawing;

namespace XiaoheiDesktopPet.DeskStage;

// The screen a game of the teaser wand is played on, as the rules count it: pixels at 100% scale, from the
// corner of the work area. The pointer is null while it is on another screen or the scene stands still.
public sealed record WandView(SizeF Area, RectangleF Window, PointF? Pointer);
