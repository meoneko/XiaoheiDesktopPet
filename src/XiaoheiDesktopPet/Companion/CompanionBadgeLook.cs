using XiaoheiDesktopPet.Theme;

namespace XiaoheiDesktopPet.Companion;

public sealed class CompanionBadgeLook
{
    public const double Height = 26;
    public const double MaxWidth = 320;

    private const double IconSize = 14;
    private const double IconViewSize = 24;
    private const double IconLeft = 8;

    private static readonly CompanionBadgeLook Thinking = new(
        "Đang nghĩ",
        Color.FromRgb(190, 170, 255),
        "M9,17 L15,17 M10,21 L14,21 M12,3 A6,6 0 0 0 9,14 L9,17 M12,3 A6,6 0 0 1 15,14 L15,17");
    private static readonly CompanionBadgeLook Coding = new(
        "Đang viết code", Color.FromRgb(110, 196, 255), "M8,7 L3,12 L8,17 M16,7 L21,12 L16,17 M14,5 L10,19");
    private static readonly CompanionBadgeLook Waiting = new(
        "Chờ bạn duyệt",
        Color.FromRgb(255, 200, 77),
        "M6,3 L18,3 M6,21 L18,21 M7,3 L7,7 L17,17 L17,21 M17,3 L17,7 L7,17 L7,21");
    private static readonly CompanionBadgeLook Done = new(
        "Xong", Color.FromRgb(94, 220, 154), "M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 M8,12 L11,15 L16,9");
    private static readonly CompanionBadgeLook Failed = new("Gặp lỗi", Color.FromRgb(255, 133, 133), VectorIcons.IconWarning);

    public string Label { get; }
    public Color Color { get; }
    public Geometry Icon { get; }
    public Brush Brush { get; }
    public Pen IconPen { get; }
    public Pen BorderPen { get; }

    private CompanionBadgeLook(string label, Color color, string iconPath)
    {
        Label = label;
        Color = color;
        Geometry icon = Geometry.Parse(iconPath).Clone();
        double scale = IconSize / IconViewSize;
        icon.Transform = new MatrixTransform(scale, 0, 0, scale, IconLeft, (Height - IconSize) / 2);
        icon.Freeze();
        Icon = icon;

        var brush = new SolidColorBrush(color);
        brush.Freeze();
        Brush = brush;

        IconPen = IconPenFor(brush);
        BorderPen = new Pen(brush, 1);
        BorderPen.Freeze();
    }

    public static Pen IconPenFor(Brush brush)
    {
        var pen = new Pen(brush, 1.5)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();
        return pen;
    }

    public static CompanionBadgeLook For(CompanionState state)
    {
        return state switch
        {
            CompanionState.Thinking => Thinking,
            CompanionState.Coding => Coding,
            CompanionState.WaitingApproval => Waiting,
            CompanionState.Done => Done,
            _ => Failed
        };
    }

    public static string ToolName(string source)
    {
        return source switch
        {
            "claude-code" => "Claude",
            "codex" => "Codex",
            "antigravity" => "Antigravity",
            "manual" => "Thủ công",
            _ => source
        };
    }
}
