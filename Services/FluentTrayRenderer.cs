using System.Drawing.Drawing2D;
using XiaoheiDesktopPet.UI.Theme;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Renders WinForms tray context menus with Fluent Light, Dark, and High Contrast surfaces.
/// </summary>
public sealed class FluentTrayRenderer : WinForms.ToolStripProfessionalRenderer
{
    private const int SeparatorHorizontalInset = 10;
    private const int CheckBoxInset = 2;
    private const float CheckStrokeWidth = 1.8f;

    private readonly Drawing.Color _textPrimary;
    private readonly Drawing.Color _textSecondary;
    private readonly Drawing.Color _accent;
    private readonly Drawing.Color _onAccent;
    private readonly Drawing.Color _checkFill;
    private readonly bool _isHighContrast;

    public FluentThemePalette Palette { get; }

    public FluentTrayRenderer(FluentThemePalette palette)
        : base(new FluentTrayColorTable(palette))
    {
        Palette = palette;
        RoundedEdges = false;
        _isHighContrast = palette.Mode == FluentThemeMode.HighContrast;
        _textPrimary = FluentTrayColorTable.ToDrawingColor(palette.TextPrimary);
        _textSecondary = FluentTrayColorTable.ToDrawingColor(palette.TextSecondary);
        _accent = FluentTrayColorTable.ToDrawingColor(palette.Accent);
        _onAccent = FluentTrayColorTable.ToDrawingColor(palette.OnAccent);
        _checkFill = _isHighContrast
            ? _accent
            : FluentTrayColorTable.BlendOver(palette.AccentSoft, palette.CardBackground);
    }

    protected override void OnRenderItemText(WinForms.ToolStripItemTextRenderEventArgs e)
    {
        if (!e.Item.Enabled)
        {
            e.TextColor = _textSecondary;
        }
        else if (_isHighContrast && e.Item.Selected)
        {
            e.TextColor = _onAccent;
        }
        else
        {
            e.TextColor = _textPrimary;
        }

        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(WinForms.ToolStripArrowRenderEventArgs e)
    {
        if (e.Item is not null && !e.Item.Enabled)
        {
            e.ArrowColor = _textSecondary;
        }
        else if (_isHighContrast && (e.Item?.Selected ?? false))
        {
            e.ArrowColor = _onAccent;
        }
        else
        {
            e.ArrowColor = _textSecondary;
        }

        base.OnRenderArrow(e);
    }

    protected override void OnRenderItemCheck(WinForms.ToolStripItemImageRenderEventArgs e)
    {
        Drawing.Rectangle rect = e.ImageRectangle;
        rect.Inflate(-CheckBoxInset, -CheckBoxInset);

        using var fill = new Drawing.SolidBrush(_checkFill);
        e.Graphics.FillRectangle(fill, rect);

        Drawing.Color strokeColor = _isHighContrast ? _onAccent : _accent;
        using var pen = new Drawing.Pen(strokeColor, CheckStrokeWidth)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        SmoothingMode previousMode = e.Graphics.SmoothingMode;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var p1 = new Drawing.PointF(rect.Left + (rect.Width * 0.22f), rect.Top + (rect.Height * 0.52f));
        var p2 = new Drawing.PointF(rect.Left + (rect.Width * 0.44f), rect.Top + (rect.Height * 0.74f));
        var p3 = new Drawing.PointF(rect.Left + (rect.Width * 0.80f), rect.Top + (rect.Height * 0.28f));
        e.Graphics.DrawLines(pen, new[] { p1, p2, p3 });
        e.Graphics.SmoothingMode = previousMode;
    }

    protected override void OnRenderSeparator(WinForms.ToolStripSeparatorRenderEventArgs e)
    {
        int y = e.Item.Height / 2;
        int left = SeparatorHorizontalInset;
        int right = Math.Max(left, e.Item.Width - SeparatorHorizontalInset);
        using var pen = new Drawing.Pen(ColorTable.SeparatorDark, 1);
        e.Graphics.DrawLine(pen, left, y, right, y);
    }

    protected override void OnRenderToolStripBorder(WinForms.ToolStripRenderEventArgs e)
    {
        if (e.ToolStrip is WinForms.ToolStripDropDown)
        {
            var bounds = new Drawing.Rectangle(
                0,
                0,
                Math.Max(0, e.AffectedBounds.Width - 1),
                Math.Max(0, e.AffectedBounds.Height - 1));
            using var pen = new Drawing.Pen(ColorTable.MenuBorder, 1);
            e.Graphics.DrawRectangle(pen, bounds);
            return;
        }

        base.OnRenderToolStripBorder(e);
    }
}
