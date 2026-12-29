using System;
using System.Drawing;

namespace XiaoheiDesktopPet.DeskStage;

public static class DeskPlacement
{
    private const int DotsPerInchAtFullSize = 96;
    // The 65% keyboard layout at 100% zoom.
    private static readonly Size LayoutSize = new(420, 440);

    public static Size SizeAt(int dpi) => new(Scale(LayoutSize.Width, dpi), Scale(LayoutSize.Height, dpi));

    public static Rectangle BottomRight(Rectangle workArea, int dpi)
    {
        Size size = SizeAt(dpi);
        return new Rectangle(new Point(workArea.Right - size.Width, workArea.Bottom - size.Height), size);
    }

    private static int Scale(int length, int dpi) => (int)Math.Round(length * (double)dpi / DotsPerInchAtFullSize);
}
