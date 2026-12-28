using System.Globalization;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.UI;

// Draws at the origin. Text from agents goes into FormattedText as it is, which parses nothing.
internal static class CompanionBadgePainter
{
    private const double FontSize = 12;
    private const double TextLeft = 28;
    private const double TextGap = 8;
    private const double DotGap = 14;
    private const double RightPadding = 10;
    private const double MaxToolWidth = 96;
    private const double DotRadius = 1.5;

    private static readonly FontFamily Family = new("Segoe UI");
    private static readonly Typeface Regular = new(Family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface Bold = new(Family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    // Opaque enough to read on any wallpaper behind the transparent stage.
    private static readonly Brush Background = Frozen(Color.FromArgb(242, 22, 25, 36));
    private static readonly Brush ToolBrush = Frozen(Color.FromRgb(190, 196, 214));
    private static readonly Brush ProjectBrush = Frozen(Color.FromRgb(255, 255, 255));
    private static readonly Pen CountPen = FrozenPen(ToolBrush);

    public static double Paint(DrawingContext dc, CompanionSession session, double pixelsPerDip)
    {
        CompanionBadgeLook look = CompanionBadgeLook.For(session.State);
        FormattedText label = Text(look.Label, Bold, look.Brush, pixelsPerDip, CompanionBadgeLook.MaxWidth);
        FormattedText tool = Text(
            CompanionBadgeLook.ToolName(session.Source), Regular, ToolBrush, pixelsPerDip, MaxToolWidth);
        double toolLeft = TextLeft + label.Width + TextGap;
        double width = toolLeft + tool.Width;

        FormattedText? project = null;
        double projectLeft = width + DotGap;
        if (session.Project.Length > 0)
        {
            double room = CompanionBadgeLook.MaxWidth - projectLeft - RightPadding;
            project = Text(session.Project, Regular, ProjectBrush, pixelsPerDip, room);
            width = projectLeft + project.Width;
        }

        width = Math.Ceiling(width + RightPadding);
        Rect pill = DrawPill(dc, width, look.BorderPen);
        dc.DrawGeometry(null, look.IconPen, look.Icon);
        // Tall characters and piled up accents stay inside the badge.
        var clip = new RectangleGeometry(pill);
        clip.Freeze();
        dc.PushClip(clip);
        DrawText(dc, label, TextLeft);
        DrawText(dc, tool, toolLeft);
        if (project != null)
        {
            dc.DrawEllipse(ToolBrush, null, new Point(projectLeft - (DotGap / 2), pill.Height / 2), DotRadius, DotRadius);
            DrawText(dc, project, projectLeft);
        }

        dc.Pop();
        return width;
    }

    public static double PaintCount(DrawingContext dc, int hiddenCount, double pixelsPerDip)
    {
        FormattedText text = Text($"+{hiddenCount}", Bold, ProjectBrush, pixelsPerDip, CompanionBadgeLook.MaxWidth);
        double width = Math.Ceiling(text.Width + (RightPadding * 2));
        DrawPill(dc, width, CountPen);
        DrawText(dc, text, RightPadding);
        return width;
    }

    // Inset by half the border, so nothing is drawn outside the badge's own rectangle.
    private static Rect DrawPill(DrawingContext dc, double width, Pen border)
    {
        var pill = new Rect(0.5, 0.5, width - 1, CompanionBadgeLook.Height - 1);
        dc.DrawRoundedRectangle(Background, border, pill, pill.Height / 2, pill.Height / 2);
        return pill;
    }

    private static FormattedText Text(string value, Typeface face, Brush brush, double pixelsPerDip, double maxWidth)
    {
        return new FormattedText(
            value, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, FontSize, brush, pixelsPerDip)
        {
            MaxTextWidth = maxWidth,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis
        };
    }

    private static void DrawText(DrawingContext dc, FormattedText text, double left)
        => dc.DrawText(text, new Point(left, (CompanionBadgeLook.Height - text.Height) / 2));

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Pen FrozenPen(Brush brush)
    {
        var pen = new Pen(brush, 1);
        pen.Freeze();
        return pen;
    }
}
