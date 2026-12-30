using System.Drawing.Drawing2D;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace XiaoheiDesktopPet.Services;

public static class TrayMenuIcons
{
    private const int LogicalIconSize = 16;
    private const double ViewBoxSize = 24;
    private const double ViewBoxStroke = 2;
    private const double FlatteningTolerance = 0.02;
    private const double SmallestFittedExtent = 16;
    private const float DarkBackgroundBrightness = 0.5f;

    private static readonly Drawing.Color DarkInk = Drawing.Color.FromArgb(32, 32, 32);
    private static readonly Drawing.Color LightInk = Drawing.Color.FromArgb(242, 242, 242);

    public static void Apply(WinForms.ContextMenuStrip menu)
    {
        Drawing.Color background = menu.Renderer is WinForms.ToolStripProfessionalRenderer professional
            ? professional.ColorTable.ImageMarginGradientMiddle
            : menu.BackColor;
        Apply(menu, InkFor(background), menu.LogicalToDeviceUnits(LogicalIconSize));
    }

    public static void Release(WinForms.ToolStripDropDown menu)
    {
        foreach (WinForms.ToolStripMenuItem item in menu.Items.OfType<WinForms.ToolStripMenuItem>())
        {
            item.Image?.Dispose();
            item.Image = null;
            if (item.HasDropDownItems)
            {
                Release(item.DropDown);
            }
        }
    }

    public static Drawing.Color InkFor(Drawing.Color background)
    {
        return background.GetBrightness() < DarkBackgroundBrightness ? LightInk : DarkInk;
    }

    // GDI+ rather than RenderTargetBitmap, which comes out blank while the Windows session is disconnected.
    public static Drawing.Bitmap Render(string pathData, Drawing.Color ink, int pixelSize)
    {
        Geometry shape = Geometry.Parse(pathData);
        Rect bounds = shape.Bounds;
        double stroke = pixelSize * ViewBoxStroke / ViewBoxSize;
        double scale = (pixelSize - stroke) / Math.Max(SmallestFittedExtent, Math.Max(bounds.Width, bounds.Height));

        var bitmap = new Drawing.Bitmap(pixelSize, pixelSize);
        using var graphics = Drawing.Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.TranslateTransform(pixelSize * 0.5f, pixelSize * 0.5f);
        graphics.ScaleTransform((float)scale, (float)scale);
        graphics.TranslateTransform(
            (float)-(bounds.Left + (bounds.Width * 0.5)), (float)-(bounds.Top + (bounds.Height * 0.5)));

        using var pen = new Drawing.Pen(ink, (float)(stroke / scale));
        pen.StartCap = LineCap.Round;
        pen.EndCap = LineCap.Round;
        pen.LineJoin = LineJoin.Round;
        using GraphicsPath outline = ToGraphicsPath(shape);
        graphics.DrawPath(pen, outline);
        return bitmap;
    }

    private static void Apply(WinForms.ToolStripDropDown menu, Drawing.Color ink, int pixelSize)
    {
        menu.ImageScalingSize = new Drawing.Size(pixelSize, pixelSize);
        foreach (WinForms.ToolStripMenuItem item in menu.Items.OfType<WinForms.ToolStripMenuItem>())
        {
            if (item.Tag is string pathData)
            {
                Drawing.Image? previous = item.Image;
                item.Image = Render(pathData, ink, pixelSize);
                previous?.Dispose();
            }

            if (item.HasDropDownItems)
            {
                Apply(item.DropDown, ink, pixelSize);
            }
        }
    }

    private static GraphicsPath ToGraphicsPath(Geometry shape)
    {
        var path = new GraphicsPath();
        foreach (PathFigure figure in shape.GetFlattenedPathGeometry(FlatteningTolerance, ToleranceType.Absolute).Figures)
        {
            var points = new List<Drawing.PointF> { ToPointF(figure.StartPoint) };
            foreach (PathSegment segment in figure.Segments)
            {
                if (segment is PolyLineSegment polyLine)
                {
                    points.AddRange(polyLine.Points.Select(ToPointF));
                }
                else if (segment is LineSegment line)
                {
                    points.Add(ToPointF(line.Point));
                }
            }

            path.StartFigure();
            path.AddLines(points.ToArray());
            if (figure.IsClosed)
            {
                path.CloseFigure();
            }
        }

        return path;
    }

    private static Drawing.PointF ToPointF(Point point)
    {
        return new Drawing.PointF((float)point.X, (float)point.Y);
    }
}
