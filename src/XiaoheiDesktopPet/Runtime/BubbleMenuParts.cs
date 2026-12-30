using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Theme;

namespace XiaoheiDesktopPet.Runtime;

/// <summary>The colors and the small buttons that both Bubble Menu styles are made of.</summary>
internal static class BubbleMenuParts
{
    // Palette constants (frosted dark obsidian glass — crisp on both dark and light wallpapers)
    public static readonly Color GlassBg = Color.FromArgb(236, 22, 25, 36);
    public static readonly Color GlassBorder = Color.FromArgb(52, 255, 255, 255);
    public static readonly Color TileBg = Color.FromArgb(18, 255, 255, 255);
    public static readonly Color TileHoverBg = Color.FromArgb(34, 255, 255, 255);
    public static readonly Color TileBorder = Color.FromArgb(24, 255, 255, 255);
    public static readonly Color TextPrimary = Color.FromRgb(243, 246, 252);
    public static readonly Color TextMuted = Color.FromRgb(154, 165, 186);

    public static Border CreateCompactHeaderPill(
        string iconData,
        string label,
        string tooltip,
        Action onClick,
        Thickness? margin = null,
        Color? accentTint = null,
        Color? accentFg = null)
    {
        var fg = accentFg ?? Color.FromRgb(203, 213, 225);
        var bgNormal = accentTint ?? TileBg;
        var bgHover = accentTint.HasValue
            ? Color.FromArgb(
                (byte)Math.Min(255, accentTint.Value.A + 28),
                accentTint.Value.R, accentTint.Value.G, accentTint.Value.B)
            : TileHoverBg;

        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(VectorIconElement.Create(iconData, fg, 11.5, new Thickness(0, 0, 4, 0)));
        row.Children.Add(new TextBlock
        {
            Text = label,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(fg),
            VerticalAlignment = VerticalAlignment.Center
        });

        var pill = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(7, 4, 7, 4),
            Margin = margin ?? new Thickness(0),
            Background = new SolidColorBrush(bgNormal),
            BorderBrush = new SolidColorBrush(TileBorder),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            ToolTip = tooltip,
            Child = row
        };

        return AsButton(pill, bgNormal, bgHover, onClick);
    }

    public static Border CreateIconOnlyButton(string iconData, Color fg, string tooltip, Action onClick, Thickness? margin = null)
    {
        var btn = new Border
        {
            Width = 24,
            Height = 24,
            CornerRadius = new CornerRadius(8),
            Margin = margin ?? new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            Cursor = Cursors.Hand,
            ToolTip = tooltip,
            Child = VectorIconElement.Create(iconData, fg, 12)
        };

        return AsButton(btn, Colors.Transparent, TileHoverBg, onClick);
    }

    public static Border CreateStepperButton(string symbol, Action onClick)
    {
        var btn = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(7),
            Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
            Cursor = Cursors.Hand,
            Child = new TextBlock
            {
                Text = symbol,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(TextPrimary),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, -1, 0, 0)
            }
        };

        return AsButton(btn, Color.FromArgb(30, 255, 255, 255), Color.FromArgb(55, 255, 255, 255), onClick);
    }

    public static Border CreateSkinSwatchDot(PetSkin skin, bool selected, Action onClick, double size = 20)
    {
        var ring = new Border
        {
            Width = size + 4,
            Height = size + 4,
            CornerRadius = new CornerRadius((size + 4) * 0.5),
            Padding = new Thickness(2),
            Margin = new Thickness(2.5, 0, 2.5, 0),
            BorderBrush = new SolidColorBrush(selected ? Color.FromRgb(129, 140, 248) : Colors.Transparent),
            BorderThickness = new Thickness(1.8),
            Cursor = Cursors.Hand,
            ToolTip = skin.Name,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new ScaleTransform(1.0, 1.0),
            Child = new Border
            {
                CornerRadius = new CornerRadius(size * 0.5),
                Background = new SolidColorBrush(skin.BodyColor),
                BorderBrush = new SolidColorBrush(Color.FromArgb(145, 255, 255, 255)),
                BorderThickness = new Thickness(1)
            }
        };

        ring.MouseEnter += (_, _) => AnimateScale(ring, 1.16);
        ring.MouseLeave += (_, _) => AnimateScale(ring, 1.0);
        OnClick(ring, onClick);
        return ring;
    }

    /// <summary>Gives a border its hover color and its click.</summary>
    public static Border AsButton(Border border, Color normal, Color hover, Action onClick)
    {
        border.MouseEnter += (_, _) => border.Background = new SolidColorBrush(hover);
        border.MouseLeave += (_, _) => border.Background = new SolidColorBrush(normal);
        OnClick(border, onClick);
        return border;
    }

    public static void OnClick(UIElement element, Action onClick)
    {
        element.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };
    }

    public static void AnimateScale(UIElement element, double target)
    {
        if (element.RenderTransform is not ScaleTransform st)
        {
            st = new ScaleTransform(1.0, 1.0);
            element.RenderTransform = st;
        }

        var dur = TimeSpan.FromMilliseconds(110);
        var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(target, dur) { EasingFunction = ease });
        st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(target, dur) { EasingFunction = ease });
    }

    public static DropShadowEffect CreateDeepShadow() => new()
    {
        BlurRadius = 22,
        ShadowDepth = 6,
        Opacity = 0.36,
        Color = Colors.Black
    };
}
