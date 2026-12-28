using System.Globalization;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.UI;

// Draws at the origin: a card, unlike the pills of the badges, under a heading the agent cannot write, so no note
// reads as the pet's own. The text goes into FormattedText as it is, which parses nothing.
internal static class CompanionNotePainter
{
    private const double HeadingSize = 11;
    private const double BodySize = 13;
    private const double MaxBodyWidth = 260;
    private const int MaxLines = 5;
    private const double Padding = 12;
    private const double Gap = 4;
    private const double IconSize = 13;
    private const double IconViewSize = 24;
    private const double IconGap = 6;
    private const double Corner = 8;
    private const double BorderWidth = 1.5;

    private static readonly FontFamily Family = new("Segoe UI");
    private static readonly Typeface Regular = new(Family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface Bold = new(Family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    // Its own ground, so it reads on a light or a dark wallpaper.
    private static readonly Brush Background = Frozen(Color.FromArgb(242, 22, 25, 36));
    private static readonly Brush BodyBrush = Frozen(Color.FromRgb(255, 255, 255));
    private static readonly Look Message = new(
        "Trợ lý AI nhắn", Color.FromRgb(160, 200, 255), "M3,5 L21,5 L21,16 L11,16 L6,20 L6,16 L3,16 Z");
    private static readonly Look Milestone = new(
        "Trợ lý AI báo cột mốc", Color.FromRgb(255, 150, 190), "M6,21 L6,4 L19,4 L15,9 L19,14 L6,14");

    public static Size Paint(DrawingContext dc, CompanionNote note, double pixelsPerDip)
    {
        Look look = note.IsMilestone ? Milestone : Message;
        FormattedText heading = Text(look.Heading, Bold, HeadingSize, look.Brush, pixelsPerDip);
        FormattedText body = Text(note.Text, Regular, BodySize, BodyBrush, pixelsPerDip);
        body.MaxLineCount = MaxLines;
        body.Trimming = TextTrimming.CharacterEllipsis;

        double headingWidth = IconSize + IconGap + heading.Width;
        double width = Math.Ceiling(Math.Max(headingWidth, body.Width) + (Padding * 2));
        double height = Math.Ceiling(Padding + heading.Height + Gap + body.Height + Padding);

        // Inset by half the border, so nothing is drawn outside the card's own rectangle.
        var card = new Rect(BorderWidth / 2, BorderWidth / 2, width - BorderWidth, height - BorderWidth);
        dc.DrawRoundedRectangle(Background, look.BorderPen, card, Corner, Corner);
        dc.PushTransform(new TranslateTransform(Padding, Padding + ((heading.Height - IconSize) / 2)));
        dc.DrawGeometry(null, look.IconPen, look.Icon);
        dc.Pop();
        dc.DrawText(heading, new Point(Padding + IconSize + IconGap, Padding));
        // Piled up accents must neither leave the card nor paint over the heading.
        var clip = new RectangleGeometry(new Rect(0, Padding + heading.Height, width, height - Padding - heading.Height));
        clip.Freeze();
        dc.PushClip(clip);
        dc.DrawText(body, new Point(Padding, Padding + heading.Height + Gap));
        dc.Pop();
        return new Size(width, height);
    }

    private static FormattedText Text(string value, Typeface face, double size, Brush brush, double pixelsPerDip)
    {
        return new FormattedText(
            value, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, pixelsPerDip)
        {
            MaxTextWidth = MaxBodyWidth
        };
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private sealed class Look
    {
        public string Heading { get; }
        public Brush Brush { get; }
        public Pen BorderPen { get; }
        public Pen IconPen { get; }
        public Geometry Icon { get; }

        public Look(string heading, Color color, string iconPath)
        {
            Heading = heading;
            Brush = Frozen(color);
            BorderPen = new Pen(Brush, BorderWidth);
            BorderPen.Freeze();
            IconPen = CompanionBadgeLook.IconPenFor(Brush);
            Geometry icon = Geometry.Parse(iconPath).Clone();
            icon.Transform = new ScaleTransform(IconSize / IconViewSize, IconSize / IconViewSize);
            icon.Freeze();
            Icon = icon;
        }
    }
}
