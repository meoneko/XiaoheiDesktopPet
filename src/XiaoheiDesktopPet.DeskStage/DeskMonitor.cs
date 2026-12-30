using System.Drawing;

namespace XiaoheiDesktopPet.DeskStage;

public sealed record DeskMonitor(string Name, Rectangle Bounds, Rectangle WorkArea, int Dpi, bool IsPrimary);
