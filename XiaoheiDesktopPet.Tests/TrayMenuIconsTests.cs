using System;
using System.Linq;
using XiaoheiDesktopPet.Services;
using XiaoheiDesktopPet.UI;
using Xunit;
using Drawing = System.Drawing;

namespace XiaoheiDesktopPet.Tests;

public sealed class TrayMenuIconsTests
{
    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    [InlineData(32)]
    public void Tray_icon_is_a_single_colour_drawing_at_the_requested_pixel_size(int size)
    {
        Drawing.Color ink = Drawing.Color.FromArgb(32, 64, 96);

        using Drawing.Bitmap icon = TrayMenuIcons.Render(VectorIcons.IconPin, ink, size);

        Assert.Equal(new Drawing.Size(size, size), icon.Size);
        Drawing.Color[] solid = Enumerable
            .Range(0, size * size)
            .Select(i => icon.GetPixel(i % size, i / size))
            .Where(pixel => pixel.A == byte.MaxValue)
            .ToArray();
        Assert.NotEmpty(solid);
        Assert.All(solid, pixel => Assert.InRange(Math.Abs(pixel.B - ink.B), 0, 2));
        Assert.Equal(0, icon.GetPixel(0, 0).A);
    }

    [Theory]
    [InlineData(255, 255, 255)]
    [InlineData(241, 241, 241)]
    [InlineData(32, 32, 32)]
    [InlineData(0, 0, 0)]
    public void Tray_icon_ink_contrasts_with_the_menu_background(int red, int green, int blue)
    {
        Drawing.Color background = Drawing.Color.FromArgb(red, green, blue);

        Drawing.Color ink = TrayMenuIcons.InkFor(background);

        Assert.True(Math.Abs(ink.GetBrightness() - background.GetBrightness()) > 0.6f);
    }
}
