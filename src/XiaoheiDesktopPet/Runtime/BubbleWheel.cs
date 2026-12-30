using System.Windows.Controls;
using System.Windows.Shapes;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.Theme;
using XiaoheiDesktopPet.World;
using static XiaoheiDesktopPet.Runtime.BubbleMenuParts;
using static XiaoheiDesktopPet.Theme.VectorIcons;

namespace XiaoheiDesktopPet.Runtime;

/// <summary>Radial Cat Wheel: five orbs on an arc around the head of the pet, three of which open a bar above it.</summary>
internal sealed class BubbleWheel
{
    public const double Width = 350;
    public const double Height = 190;

    private enum Bar { None, Tricks, Squad, Skins }

    private readonly PetWorld _world;
    private readonly SettingsStore _settings;
    private readonly BubbleMenuActions _actions;
    private readonly Action _redraw;

    private Bar _bar = Bar.None;

    public BubbleWheel(PetWorld world, SettingsStore settings, BubbleMenuActions actions, Action redraw)
    {
        _world = world;
        _settings = settings;
        _actions = actions;
        _redraw = redraw;
    }

    /// <summary>The next wheel that is built has no bar open.</summary>
    public void CloseBar() => _bar = Bar.None;

    /// <summary>The bar that the pressed orb opens, or null.</summary>
    public Border? BuildOpenBar() => _bar == Bar.None ? null : BuildBar();

    public Canvas Build()
    {
        const double cx = Width * 0.5;
        const double cy = Height - 22;
        const double radius = 108;

        var wheelCanvas = new Canvas
        {
            Width = Width,
            Height = Height,
            Background = null,
            RenderTransformOrigin = new Point(0.5, 0.85)
        };

        // Subtle dashed semi-circular guide arc
        var arcPath = new Path
        {
            Data = Geometry.Parse($"M {cx - radius:F1},{cy:F1} A {radius:F1},{radius:F1} 0 0 1 {cx + radius:F1},{cy:F1}"),
            Stroke = new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)),
            StrokeThickness = 1.4,
            StrokeDashArray = new DoubleCollection { 4, 5 },
            IsHitTestVisible = false
        };
        wheelCanvas.Children.Add(arcPath);

        // 5 Orbs arrayed smoothly on the upper semi-circle
        var orbs = new (string Icon, string Label, double AngleDeg, Color Accent, bool IsActive, bool IsSkinOrb, Action OnClick)[]
        {
            (IconSlingshot, "Súng cao su", -160, Color.FromRgb(251, 113, 133), _world.SlingshotModeArmed, false,
                _actions.ToggleSlingshot),
            (IconSpark, "Biến trò", -125, Color.FromRgb(251, 191, 36), _bar == Bar.Tricks, false, () => ToggleBar(Bar.Tricks)),
            (IconPaw, $"Đội ({_world.MiniBlobCount})", -90, Color.FromRgb(56, 189, 248), _bar == Bar.Squad, false,
                () => ToggleBar(Bar.Squad)),
            (IconRecall, "Gọi về", -55, Color.FromRgb(52, 211, 153), false, false, _actions.RecallAll),
            (IconPalette, "Skin", -20, Color.FromRgb(192, 132, 252), _bar == Bar.Skins, true, () => ToggleBar(Bar.Skins))
        };

        foreach (var o in orbs)
        {
            double rad = o.AngleDeg * Math.PI / 180.0;
            double ox = cx + Math.Cos(rad) * radius;
            double oy = cy + Math.Sin(rad) * radius;

            var orbWidget = CreateRadialOrb(o.Icon, o.Label, o.Accent, o.IsActive, o.IsSkinOrb, o.OnClick);
            orbWidget.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double ow = orbWidget.DesiredSize.Width;

            Canvas.SetLeft(orbWidget, ox - ow * 0.5);
            Canvas.SetTop(orbWidget, oy - 24); // Align circle center on the arc
            wheelCanvas.Children.Add(orbWidget);
        }

        Border centerPill = BuildDock();
        centerPill.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(centerPill, cx - centerPill.DesiredSize.Width * 0.5);
        Canvas.SetTop(centerPill, cy - 30);
        wheelCanvas.Children.Add(centerPill);
        return wheelCanvas;
    }

    private Border BuildDock()
    {
        var centerPill = new Border
        {
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(5, 4, 5, 4),
            Background = new SolidColorBrush(GlassBg),
            BorderBrush = new SolidColorBrush(GlassBorder),
            BorderThickness = new Thickness(1),
            Effect = CreateDeepShadow()
        };

        var centerStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        centerStack.Children.Add(CreateCompactHeaderPill(
            IconCard,
            "Thẻ kính",
            "Chuyển sang kiểu Neko Glass Card",
            _actions.ToggleMenuStyle,
            accentTint: Color.FromArgb(42, 129, 140, 248),
            accentFg: Color.FromRgb(165, 180, 252)));

        centerStack.Children.Add(CreateIconOnlyButton(
            IconSettings, TextMuted, SettingLabels.Settings, _actions.OpenSettings, margin: new Thickness(4, 0, 0, 0)));

        centerStack.Children.Add(CreateIconOnlyButton(
            IconClose,
            TextMuted,
            "Đóng menu (Esc)",
            _actions.CloseMenu,
            margin: new Thickness(4, 0, 0, 0)));

        centerPill.Child = centerStack;
        return centerPill;
    }

    private void ToggleBar(Bar bar)
    {
        _bar = _bar == bar ? Bar.None : bar;
        _redraw();
    }

    private Border BuildBar()
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        switch (_bar)
        {
            case Bar.Tricks:
                row.Children.Add(CreateFormationPill(IconTower, "Xếp tháp", FormationMode.TowerStack));
                row.Children.Add(CreateFormationPill(IconBowling, "Bowling", FormationMode.BowlingGame));
                bool merged = _world.CurrentFormation == FormationMode.MegaMerged;
                row.Children.Add(CreateRadialSubPill(IconSpark, "Hợp thể", merged, _actions.ToggleMerge));
                row.Children.Add(CreateFormationPill(IconEye, "Ló đầu", FormationMode.PeekSquad));
                row.Children.Add(CreateRadialSubPill(IconMoon, "Ngủ trưa", false, _actions.TakeNap));
                break;

            case Bar.Squad:
                row.Children.Add(CreateFormationPill(null, "Diễu hành", FormationMode.ParadeLine));
                row.Children.Add(CreateFormationPill(null, "Quỹ đạo", FormationMode.OrbitRing));
                row.Children.Add(CreateFormationPill(null, "Tự do", FormationMode.FreeRoam));
                row.Children.Add(CreateVerticalDivider());
                row.Children.Add(CreateStepperButton("−", () => _actions.ChangeMiniCount(-1)));
                row.Children.Add(new TextBlock
                {
                    Text = _world.MiniBlobCount.ToString(),
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(TextPrimary),
                    Width = 22,
                    TextAlignment = TextAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                });
                row.Children.Add(CreateStepperButton("+", () => _actions.ChangeMiniCount(1)));
                row.Children.Add(CreateVerticalDivider());
                bool insideTaskbar = _settings.Current.WalkInsideTaskbar;
                row.Children.Add(CreateRadialSubPill(
                    IconPin, insideTaskbar ? "Mép trên" : "Trên Taskbar", false, _actions.ToggleTaskbarPosition));
                break;

            case Bar.Skins:
                for (int i = 0; i < _world.SkinRegistry.Skins.Count; i++)
                {
                    int idx = i;
                    var s = _world.SkinRegistry.Skins[i];
                    row.Children.Add(CreateSkinSwatchDot(
                        s, idx == _world.CurrentSkinIndex, () => _actions.SelectSkin(s), size: 22));
                }
                break;
        }

        return new Border
        {
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(8, 6, 8, 6),
            Background = new SolidColorBrush(GlassBg),
            BorderBrush = new SolidColorBrush(GlassBorder),
            BorderThickness = new Thickness(1.2),
            Effect = CreateDeepShadow(),
            RenderTransformOrigin = new Point(0.5, 1.0),
            Child = row
        };
    }

    private UIElement CreateRadialOrb(string iconData, string label, Color accent, bool isActive, bool isSkinOrb, Action onClick)
    {
        var stack = new StackPanel
        {
            Orientation = Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Center,
            Cursor = Cursors.Hand
        };

        var circleContent = isSkinOrb
            ? (UIElement)new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(_world.CurrentSkin.BodyColor),
                BorderBrush = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)),
                BorderThickness = new Thickness(1.6)
            }
            : VectorIconElement.Create(iconData, accent, 20);

        var normalBorder = isActive ? Color.FromArgb(220, accent.R, accent.G, accent.B) : GlassBorder;
        var normalBg = isActive ? Color.FromArgb(238, 36, 40, 58) : GlassBg;

        var orb = new Border
        {
            Width = 46,
            Height = 46,
            CornerRadius = new CornerRadius(23),
            Background = new SolidColorBrush(normalBg),
            BorderBrush = new SolidColorBrush(normalBorder),
            BorderThickness = new Thickness(isActive ? 2.0 : 1.2),
            HorizontalAlignment = HorizontalAlignment.Center,
            Effect = CreateDeepShadow(),
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new ScaleTransform(1.0, 1.0),
            Child = circleContent
        };

        var caption = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(7, 2, 7, 2),
            Margin = new Thickness(0, 4, 0, 0),
            Background = new SolidColorBrush(Color.FromArgb(215, 16, 19, 28)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(35, 255, 255, 255)),
            BorderThickness = new Thickness(0.8),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = new TextBlock
            {
                Text = label,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(TextPrimary)
            }
        };

        stack.Children.Add(orb);
        stack.Children.Add(caption);

        stack.MouseEnter += (_, _) =>
        {
            AnimateScale(orb, 1.12);
            orb.BorderBrush = new SolidColorBrush(accent);
        };
        stack.MouseLeave += (_, _) =>
        {
            AnimateScale(orb, 1.0);
            orb.BorderBrush = new SolidColorBrush(normalBorder);
        };
        OnClick(stack, onClick);

        return stack;
    }

    private Border CreateFormationPill(string? iconData, string label, FormationMode formation)
        => CreateRadialSubPill(
            iconData, label, _world.CurrentFormation == formation, () => _actions.SetFormation(formation));

    private static Border CreateRadialSubPill(string? iconData, string label, bool active, Action onClick)
    {
        var accent = Color.FromRgb(165, 180, 252);
        var fg = active ? accent : TextPrimary;
        var bgNormal = active ? Color.FromArgb(54, 99, 102, 241) : Colors.Transparent;
        var bgHover = active ? Color.FromArgb(72, 99, 102, 241) : TileHoverBg;

        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (!string.IsNullOrEmpty(iconData))
        {
            row.Children.Add(VectorIconElement.Create(iconData, fg, 13, new Thickness(0, 0, 5, 0)));
        }

        row.Children.Add(new TextBlock
        {
            Text = label,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(fg),
            VerticalAlignment = VerticalAlignment.Center
        });

        var pill = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(9, 5, 9, 5),
            Margin = new Thickness(2, 0, 2, 0),
            Background = new SolidColorBrush(bgNormal),
            Cursor = Cursors.Hand,
            Child = row
        };

        return AsButton(pill, bgNormal, bgHover, onClick);
    }

    private static Border CreateVerticalDivider() => new()
    {
        Width = 1,
        Height = 16,
        Margin = new Thickness(6, 0, 6, 0),
        Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
        VerticalAlignment = VerticalAlignment.Center
    };
}
