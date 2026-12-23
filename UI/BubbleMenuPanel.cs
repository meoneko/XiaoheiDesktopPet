using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.UI;

/// <summary>
/// Modern, context-activated overlay menu for XiaoheiDesktopPet supporting two switchable styles:
/// 1. Neko Glass Card — cohesive frosted glass companion card with inline tabs & 1-click skin swatches.
/// 2. Radial Cat Wheel — game-inspired semi-circular arc of vector orbs framing the pet's head.
/// Stays completely hidden until activated (right-click on a pet or via system tray) and auto-dismisses
/// on outside click or Esc. Built 100% with pure WPF vector paths (zero external dependencies).
/// </summary>
public sealed class BubbleMenuPanel : Canvas
{
    private enum CardTab { Tricks, Squad }
    private enum WheelSubArc { None, Tricks, Squad, Skins }

    private readonly PetWorld _world;
    private readonly Func<bool> _getWalkInsideTaskbar;
    private readonly Action<bool> _setWalkInsideTaskbar;

    private FrameworkElement? _activeContainer;
    private FrameworkElement? _radialSubBar;

    private BubbleMenuStyle _menuStyle = BubbleMenuStyle.NekoGlassCard;
    private CardTab _cardTab = CardTab.Tricks;
    private WheelSubArc _wheelSubArc = WheelSubArc.None;

    private Point _anchorPoint;
    private double _lastStageWidth = 1280;
    private double _lastStageHeight = 720;
    private bool _isOpen;

    public bool IsMenuOpen => _isOpen;
    public BubbleMenuStyle MenuStyle => _menuStyle;

    public event Action? CloseRequested;
    public event Action<BubbleMenuStyle>? MenuStyleChanged;

    // Palette constants (frosted dark obsidian glass — crisp on both dark and light wallpapers)
    private static readonly Color GlassBg = Color.FromArgb(236, 22, 25, 36);
    private static readonly Color GlassBorder = Color.FromArgb(52, 255, 255, 255);
    private static readonly Color TileBg = Color.FromArgb(18, 255, 255, 255);
    private static readonly Color TileHoverBg = Color.FromArgb(34, 255, 255, 255);
    private static readonly Color TileBorder = Color.FromArgb(24, 255, 255, 255);
    private static readonly Color TextPrimary = Color.FromRgb(243, 246, 252);
    private static readonly Color TextMuted = Color.FromRgb(154, 165, 186);

    public BubbleMenuPanel(
        PetWorld world,
        Func<bool> getWalkInsideTaskbar,
        Action<bool> setWalkInsideTaskbar)
    {
        _world = world;
        _getWalkInsideTaskbar = getWalkInsideTaskbar;
        _setWalkInsideTaskbar = setWalkInsideTaskbar;

        Visibility = Visibility.Collapsed;
        Background = null; // Empty canvas pixels remain 100% click-through
    }

    public void SetMenuStyle(BubbleMenuStyle style)
    {
        if (_menuStyle == style)
            return;

        _menuStyle = style;
        _wheelSubArc = WheelSubArc.None;
        MenuStyleChanged?.Invoke(style);

        if (_isOpen)
        {
            RebuildMenu(animate: true);
        }
    }

    public void ToggleMenuStyle()
    {
        SetMenuStyle(_menuStyle == BubbleMenuStyle.NekoGlassCard
            ? BubbleMenuStyle.RadialCatWheel
            : BubbleMenuStyle.NekoGlassCard);
    }

    public void ShowNear(Point petAnchor, double stageWidth, double stageHeight)
    {
        _anchorPoint = petAnchor;
        _lastStageWidth = stageWidth;
        _lastStageHeight = stageHeight;
        _wheelSubArc = WheelSubArc.None;
        _isOpen = true;
        Visibility = Visibility.Visible;
        RebuildMenu(animate: true);
    }

    public void HideMenu()
    {
        if (!_isOpen)
            return;

        _isOpen = false;
        _wheelSubArc = WheelSubArc.None;
        Visibility = Visibility.Collapsed;
        Children.Clear();
        _activeContainer = null;
        _radialSubBar = null;
    }

    /// <summary>
    /// Checks whether a point in stage DIPs falls inside any visible menu container or open sub-bar.
    /// Used by MainWindow to auto-dismiss cleanly when clicking anywhere outside the menu.
    /// </summary>
    public bool IsPointInsideMenu(Point p)
    {
        if (!_isOpen)
            return false;

        if (_activeContainer != null && IsInsideElement(_activeContainer, p, margin: 12))
            return true;

        if (_radialSubBar != null && IsInsideElement(_radialSubBar, p, margin: 10))
            return true;

        return false;
    }

    private bool IsInsideElement(FrameworkElement el, Point stagePoint, double margin)
    {
        double left = GetLeft(el);
        double top = GetTop(el);
        if (double.IsNaN(left) || double.IsNaN(top))
            return false;

        double w = el.ActualWidth > 0 ? el.ActualWidth : el.DesiredSize.Width;
        double h = el.ActualHeight > 0 ? el.ActualHeight : el.DesiredSize.Height;
        var rect = new Rect(left - margin, top - margin, w + margin * 2, h + margin * 2);
        return rect.Contains(stagePoint);
    }

    private void RebuildMenu(bool animate)
    {
        Children.Clear();
        _activeContainer = null;
        _radialSubBar = null;

        if (_menuStyle == BubbleMenuStyle.NekoGlassCard)
            BuildNekoGlassCard(animate);
        else
            BuildRadialCatWheel(animate);
    }

    // =========================================================================
    // STYLE 1: NEKO GLASS CARD
    // =========================================================================
    private void BuildNekoGlassCard(bool animate)
    {
        var skin = _world.CurrentSkin;
        bool insideTaskbar = _getWalkInsideTaskbar();

        var bodyStack = new StackPanel
        {
            Orientation = Orientation.Vertical
        };

        // --- Header Row: Skin dot + Name (ellipsis-safe) + Count badge | Taskbar Pin | Style Switch | Close ---
        var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleGrid = new Grid
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            ClipToBounds = true
        };
        titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var skinDot = new Border
        {
            Width = 12,
            Height = 12,
            CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(skin.BodyColor),
            BorderBrush = new SolidColorBrush(Color.FromArgb(180, 255, 255, 255)),
            BorderThickness = new Thickness(1.2),
            Margin = new Thickness(0, 0, 7, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(skinDot, 0);
        titleGrid.Children.Add(skinDot);

        var skinTitle = new TextBlock
        {
            Text = skin.Name,
            ToolTip = skin.Name,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 12.5,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(TextPrimary),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap
        };
        Grid.SetColumn(skinTitle, 1);
        titleGrid.Children.Add(skinTitle);

        var countBadge = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(6, 1.5, 6, 1.5),
            Margin = new Thickness(6, 0, 0, 0),
            Background = new SolidColorBrush(Color.FromArgb(46, 52, 211, 153)),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = $"{_world.MiniBlobCount} bé",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(110, 231, 183))
            }
        };
        Grid.SetColumn(countBadge, 2);
        titleGrid.Children.Add(countBadge);
        Grid.SetColumn(titleGrid, 0);
        headerGrid.Children.Add(titleGrid);

        var headerActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        // Taskbar stance toggle pill
        headerActions.Children.Add(CreateCompactHeaderPill(
            IconPin,
            insideTaskbar ? "Taskbar" : "Mép trên",
            "Đổi vị trí đứng trên / mép trên Taskbar",
            () =>
            {
                _setWalkInsideTaskbar(!insideTaskbar);
                RebuildMenu(animate: false);
            }));

        // Switch to Radial Cat Wheel button
        headerActions.Children.Add(CreateCompactHeaderPill(
            IconWheel,
            "Vòng",
            "Chuyển sang kiểu Radial Cat Wheel",
            ToggleMenuStyle,
            margin: new Thickness(4, 0, 0, 0),
            accentTint: Color.FromArgb(42, 129, 140, 248),
            accentFg: Color.FromRgb(165, 180, 252)));

        // Close icon button
        headerActions.Children.Add(CreateIconOnlyButton(
            IconClose,
            TextMuted,
            "Đóng menu (Esc)",
            () =>
            {
                HideMenu();
                CloseRequested?.Invoke();
            },
            margin: new Thickness(4, 0, 0, 0)));

        Grid.SetColumn(headerActions, 1);
        headerGrid.Children.Add(headerActions);
        bodyStack.Children.Add(headerGrid);

        // --- Primary 2 Quick Action Tiles: Slingshot & Recall ---
        var quickGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        quickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        quickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        quickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var slingTile = CreateQuickActionTile(
            IconSlingshot,
            _world.SlingshotModeArmed ? "Súng cao su • Bật" : "Súng cao su",
            "Shift+Kéo",
            Color.FromRgb(251, 113, 133),
            _world.SlingshotModeArmed,
            () =>
            {
                _world.ToggleSlingshotMode();
                HideMenu();
            });
        Grid.SetColumn(slingTile, 0);
        quickGrid.Children.Add(slingTile);

        var recallTile = CreateQuickActionTile(
            IconRecall,
            "Gọi cả đàn về",
            "Đúp chuột",
            Color.FromRgb(52, 211, 153),
            false,
            () =>
            {
                _world.RecallAll();
                HideMenu();
            });
        Grid.SetColumn(recallTile, 2);
        quickGrid.Children.Add(recallTile);
        bodyStack.Children.Add(quickGrid);

        // --- Segmented Tab Bar: Biến trò | Đội hình ---
        var tabBar = new Border
        {
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(3),
            Margin = new Thickness(0, 0, 0, 9),
            Background = new SolidColorBrush(Color.FromArgb(85, 8, 10, 16))
        };

        var tabGrid = new Grid();
        tabGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        tabGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var tricksTabBtn = CreateSegmentTabButton(IconSpark, "Biến trò", _cardTab == CardTab.Tricks, () =>
        {
            _cardTab = CardTab.Tricks;
            RebuildMenu(animate: false);
        });
        Grid.SetColumn(tricksTabBtn, 0);
        tabGrid.Children.Add(tricksTabBtn);

        var squadTabBtn = CreateSegmentTabButton(IconPaw, "Đội hình", _cardTab == CardTab.Squad, () =>
        {
            _cardTab = CardTab.Squad;
            RebuildMenu(animate: false);
        });
        Grid.SetColumn(squadTabBtn, 1);
        tabGrid.Children.Add(squadTabBtn);

        tabBar.Child = tabGrid;
        bodyStack.Children.Add(tabBar);

        // --- Tab Content ---
        if (_cardTab == CardTab.Tricks)
        {
            var trickGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            for (int i = 0; i < 5; i++)
                trickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var tricks = new (string Icon, string Label, bool Active, Action OnClick)[]
            {
                (IconTower, "Tháp", _world.CurrentFormation == FormationMode.TowerStack, () => { _world.SetFormation(FormationMode.TowerStack); HideMenu(); }),
                (IconBowling, "Bowling", _world.CurrentFormation == FormationMode.BowlingGame, () => { _world.SetFormation(FormationMode.BowlingGame); HideMenu(); }),
                (IconSpark, "Hợp thể", _world.CurrentFormation == FormationMode.MegaMerged, () =>
                {
                    var next = _world.CurrentFormation == FormationMode.MegaMerged ? FormationMode.FreeRoam : FormationMode.MegaMerged;
                    _world.SetFormation(next);
                    HideMenu();
                }),
                (IconEye, "Ló đầu", _world.CurrentFormation == FormationMode.PeekSquad, () => { _world.SetFormation(FormationMode.PeekSquad); HideMenu(); }),
                (IconMoon, "Ngủ", false, () => { _world.TriggerNapTime(); HideMenu(); })
            };

            for (int i = 0; i < tricks.Length; i++)
            {
                var t = tricks[i];
                var btn = CreateVerticalTrickTile(t.Icon, t.Label, t.Active, t.OnClick, i < tricks.Length - 1 ? new Thickness(0, 0, 5, 0) : new Thickness(0));
                Grid.SetColumn(btn, i);
                trickGrid.Children.Add(btn);
            }
            bodyStack.Children.Add(trickGrid);
        }
        else
        {
            var squadPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };

            var formGrid = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            formGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            formGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            formGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            formGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            formGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var f1 = CreateFormationChip("Diễu hành", _world.CurrentFormation == FormationMode.ParadeLine, () => { _world.SetFormation(FormationMode.ParadeLine); HideMenu(); });
            var f2 = CreateFormationChip("Quỹ đạo", _world.CurrentFormation == FormationMode.OrbitRing, () => { _world.SetFormation(FormationMode.OrbitRing); HideMenu(); });
            var f3 = CreateFormationChip("Tự do", _world.CurrentFormation == FormationMode.FreeRoam, () => { _world.SetFormation(FormationMode.FreeRoam); HideMenu(); });
            Grid.SetColumn(f1, 0);
            Grid.SetColumn(f2, 2);
            Grid.SetColumn(f3, 4);
            formGrid.Children.Add(f1);
            formGrid.Children.Add(f2);
            formGrid.Children.Add(f3);
            squadPanel.Children.Add(formGrid);

            // Mini-blob count stepper row
            var stepperRow = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 5, 8, 5),
                Background = new SolidColorBrush(TileBg),
                BorderBrush = new SolidColorBrush(TileBorder),
                BorderThickness = new Thickness(1)
            };

            var stepGrid = new Grid();
            stepGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stepGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            stepGrid.Children.Add(new TextBlock
            {
                Text = "Số lượng Hắc Hưu (3–12)",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11.5,
                Foreground = new SolidColorBrush(TextMuted),
                VerticalAlignment = VerticalAlignment.Center
            });

            var stepBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            stepBtns.Children.Add(CreateStepperButton("−", () =>
            {
                _world.SetMiniBlobCount(_world.MiniBlobCount - 1);
                RebuildMenu(animate: false);
            }));
            stepBtns.Children.Add(new TextBlock
            {
                Text = _world.MiniBlobCount.ToString(),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(TextPrimary),
                Width = 24,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
            stepBtns.Children.Add(CreateStepperButton("+", () =>
            {
                _world.SetMiniBlobCount(_world.MiniBlobCount + 1);
                RebuildMenu(animate: false);
            }));
            Grid.SetColumn(stepBtns, 1);
            stepGrid.Children.Add(stepBtns);

            stepperRow.Child = stepGrid;
            squadPanel.Children.Add(stepperRow);
            bodyStack.Children.Add(squadPanel);
        }

        // --- Footer: 1-Click Skin Swatch Bar ---
        var skinFooter = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 9, 0, 0)
        };

        var skinGrid = new Grid();
        skinGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        skinGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        skinGrid.Children.Add(new TextBlock
        {
            Text = "Màu lông",
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11,
            FontWeight = FontWeights.Medium,
            Foreground = new SolidColorBrush(TextMuted),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });

        var swatches = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };

        for (int i = 0; i < Services.SpritePackLoader.Skins.Count; i++)
        {
            int idx = i;
            var s = Services.SpritePackLoader.Skins[i];
            swatches.Children.Add(CreateSkinSwatchDot(s, idx == _world.CurrentSkinIndex, () =>
            {
                _world.SelectSkin(idx);
                RebuildMenu(animate: false);
            }));
        }

        Grid.SetColumn(swatches, 1);
        skinGrid.Children.Add(swatches);
        skinFooter.Child = skinGrid;
        bodyStack.Children.Add(skinFooter);

        // --- Card Shell ---
        var card = new Border
        {
            Width = 348,
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(13),
            Background = new SolidColorBrush(GlassBg),
            BorderBrush = new SolidColorBrush(GlassBorder),
            BorderThickness = new Thickness(1.2),
            Effect = CreateDeepShadow(),
            RenderTransformOrigin = new Point(0.5, 0.9),
            Child = bodyStack
        };

        card.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double cardW = card.DesiredSize.Width;
        double cardH = card.DesiredSize.Height;

        double left = Math.Clamp(_anchorPoint.X - cardW * 0.5, 14, Math.Max(14, _lastStageWidth - cardW - 14));
        double top = Math.Clamp(_anchorPoint.Y - cardH - 54, 16, Math.Max(16, _lastStageHeight - cardH - 64));

        SetLeft(card, left);
        SetTop(card, top);
        Children.Add(card);
        _activeContainer = card;

        if (animate)
            AnimatePopIn(card);
    }

    // =========================================================================
    // STYLE 2: RADIAL CAT WHEEL
    // =========================================================================
    private void BuildRadialCatWheel(bool animate)
    {
        const double wheelW = 350;
        const double wheelH = 190;
        const double cx = wheelW * 0.5;
        const double cy = wheelH - 22;
        const double radius = 108;

        var wheelCanvas = new Canvas
        {
            Width = wheelW,
            Height = wheelH,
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
            (IconSlingshot, "Súng cao su", -160, Color.FromRgb(251, 113, 133), _world.SlingshotModeArmed, false, () =>
            {
                _world.ToggleSlingshotMode();
                HideMenu();
            }),
            (IconSpark, "Biến trò", -125, Color.FromRgb(251, 191, 36), _wheelSubArc == WheelSubArc.Tricks, false, () =>
            {
                _wheelSubArc = _wheelSubArc == WheelSubArc.Tricks ? WheelSubArc.None : WheelSubArc.Tricks;
                RebuildMenu(animate: false);
            }),
            (IconPaw, $"Đội ({_world.MiniBlobCount})", -90, Color.FromRgb(56, 189, 248), _wheelSubArc == WheelSubArc.Squad, false, () =>
            {
                _wheelSubArc = _wheelSubArc == WheelSubArc.Squad ? WheelSubArc.None : WheelSubArc.Squad;
                RebuildMenu(animate: false);
            }),
            (IconRecall, "Gọi về", -55, Color.FromRgb(52, 211, 153), false, false, () =>
            {
                _world.RecallAll();
                HideMenu();
            }),
            (IconPalette, "Skin", -20, Color.FromRgb(192, 132, 252), _wheelSubArc == WheelSubArc.Skins, true, () =>
            {
                _wheelSubArc = _wheelSubArc == WheelSubArc.Skins ? WheelSubArc.None : WheelSubArc.Skins;
                RebuildMenu(animate: false);
            })
        };

        foreach (var o in orbs)
        {
            double rad = o.AngleDeg * Math.PI / 180.0;
            double ox = cx + Math.Cos(rad) * radius;
            double oy = cy + Math.Sin(rad) * radius;

            var orbWidget = CreateRadialOrb(o.Icon, o.Label, o.Accent, o.IsActive, o.IsSkinOrb, o.OnClick);
            orbWidget.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double ow = orbWidget.DesiredSize.Width;
            double oh = orbWidget.DesiredSize.Height;

            SetLeft(orbWidget, ox - ow * 0.5);
            SetTop(orbWidget, oy - 24); // Align circle center on the arc
            wheelCanvas.Children.Add(orbWidget);
        }

        // Center-bottom mini dock: Switch to Neko Glass Card + Close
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
            ToggleMenuStyle,
            accentTint: Color.FromArgb(42, 129, 140, 248),
            accentFg: Color.FromRgb(165, 180, 252)));

        centerStack.Children.Add(CreateIconOnlyButton(
            IconClose,
            TextMuted,
            "Đóng menu (Esc)",
            () =>
            {
                HideMenu();
                CloseRequested?.Invoke();
            },
            margin: new Thickness(4, 0, 0, 0)));

        centerPill.Child = centerStack;
        centerPill.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        SetLeft(centerPill, cx - centerPill.DesiredSize.Width * 0.5);
        SetTop(centerPill, cy - 30);
        wheelCanvas.Children.Add(centerPill);

        // Position wheel cleanly around the pet's head
        double wheelLeft = Math.Clamp(_anchorPoint.X - wheelW * 0.5, 16, Math.Max(16, _lastStageWidth - wheelW - 16));
        double wheelTop = Math.Clamp(_anchorPoint.Y - wheelH - 18, 62, Math.Max(62, _lastStageHeight - wheelH - 54));

        SetLeft(wheelCanvas, wheelLeft);
        SetTop(wheelCanvas, wheelTop);
        Children.Add(wheelCanvas);
        _activeContainer = wheelCanvas;

        if (animate)
            AnimatePopIn(wheelCanvas);

        // --- Optional Upper Floating Sub-Bar for Tricks / Squad / Skins ---
        if (_wheelSubArc != WheelSubArc.None)
        {
            var subBar = BuildRadialSubBar(_wheelSubArc);
            subBar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double sw = subBar.DesiredSize.Width;
            double sh = subBar.DesiredSize.Height;

            double subLeft = Math.Clamp(wheelLeft + (wheelW - sw) * 0.5, 14, Math.Max(14, _lastStageWidth - sw - 14));
            double subTop = Math.Max(12, wheelTop - sh - 8);

            SetLeft(subBar, subLeft);
            SetTop(subBar, subTop);
            Children.Add(subBar);
            _radialSubBar = subBar;
            AnimatePopIn(subBar);
        }
    }

    private Border BuildRadialSubBar(WheelSubArc kind)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        switch (kind)
        {
            case WheelSubArc.Tricks:
                row.Children.Add(CreateRadialSubPill(IconTower, "Xếp tháp", _world.CurrentFormation == FormationMode.TowerStack, () => { _world.SetFormation(FormationMode.TowerStack); HideMenu(); }));
                row.Children.Add(CreateRadialSubPill(IconBowling, "Bowling", _world.CurrentFormation == FormationMode.BowlingGame, () => { _world.SetFormation(FormationMode.BowlingGame); HideMenu(); }));
                row.Children.Add(CreateRadialSubPill(IconSpark, "Hợp thể", _world.CurrentFormation == FormationMode.MegaMerged, () =>
                {
                    var next = _world.CurrentFormation == FormationMode.MegaMerged ? FormationMode.FreeRoam : FormationMode.MegaMerged;
                    _world.SetFormation(next);
                    HideMenu();
                }));
                row.Children.Add(CreateRadialSubPill(IconEye, "Ló đầu", _world.CurrentFormation == FormationMode.PeekSquad, () => { _world.SetFormation(FormationMode.PeekSquad); HideMenu(); }));
                row.Children.Add(CreateRadialSubPill(IconMoon, "Ngủ trưa", false, () => { _world.TriggerNapTime(); HideMenu(); }));
                break;

            case WheelSubArc.Squad:
                row.Children.Add(CreateRadialSubPill(null, "Diễu hành", _world.CurrentFormation == FormationMode.ParadeLine, () => { _world.SetFormation(FormationMode.ParadeLine); HideMenu(); }));
                row.Children.Add(CreateRadialSubPill(null, "Quỹ đạo", _world.CurrentFormation == FormationMode.OrbitRing, () => { _world.SetFormation(FormationMode.OrbitRing); HideMenu(); }));
                row.Children.Add(CreateRadialSubPill(null, "Tự do", _world.CurrentFormation == FormationMode.FreeRoam, () => { _world.SetFormation(FormationMode.FreeRoam); HideMenu(); }));
                row.Children.Add(CreateVerticalDivider());
                row.Children.Add(CreateStepperButton("−", () => { _world.SetMiniBlobCount(_world.MiniBlobCount - 1); RebuildMenu(animate: false); }));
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
                row.Children.Add(CreateStepperButton("+", () => { _world.SetMiniBlobCount(_world.MiniBlobCount + 1); RebuildMenu(animate: false); }));
                row.Children.Add(CreateVerticalDivider());
                bool insideTaskbar = _getWalkInsideTaskbar();
                row.Children.Add(CreateRadialSubPill(IconPin, insideTaskbar ? "Mép trên" : "Trên Taskbar", false, () =>
                {
                    _setWalkInsideTaskbar(!insideTaskbar);
                    RebuildMenu(animate: false);
                }));
                break;

            case WheelSubArc.Skins:
                for (int i = 0; i < Services.SpritePackLoader.Skins.Count; i++)
                {
                    int idx = i;
                    var s = Services.SpritePackLoader.Skins[i];
                    row.Children.Add(CreateSkinSwatchDot(s, idx == _world.CurrentSkinIndex, () =>
                    {
                        _world.SelectSkin(idx);
                        RebuildMenu(animate: false);
                    }, size: 22));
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

    // =========================================================================
    // UI COMPONENT BUILDERS
    // =========================================================================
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
            : CreateVectorIcon(iconData, accent, 20);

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
        stack.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };

        return stack;
    }

    private static Border CreateQuickActionTile(string iconData, string title, string shortcut, Color accent, bool active, Action onClick)
    {
        var bgNormal = active ? Color.FromArgb(52, accent.R, accent.G, accent.B) : TileBg;
        var bgHover = active ? Color.FromArgb(72, accent.R, accent.G, accent.B) : TileHoverBg;
        var borderCol = active ? Color.FromArgb(145, accent.R, accent.G, accent.B) : TileBorder;

        var topRow = new Grid { Margin = new Thickness(0, 0, 0, 7) };
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var iconBox = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(active ? accent : Color.FromArgb(44, accent.R, accent.G, accent.B)),
            Child = CreateVectorIcon(iconData, active ? Colors.White : accent, 15)
        };
        topRow.Children.Add(iconBox);

        var badge = new Border
        {
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(5, 1.5, 5, 1.5),
            Background = new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock
            {
                Text = shortcut,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(196, 204, 222))
            }
        };
        Grid.SetColumn(badge, 1);
        topRow.Children.Add(badge);

        var stack = new StackPanel();
        stack.Children.Add(topRow);
        stack.Children.Add(new TextBlock
        {
            Text = title,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(TextPrimary)
        });

        var tile = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(9, 8, 9, 8),
            Background = new SolidColorBrush(bgNormal),
            BorderBrush = new SolidColorBrush(borderCol),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            Child = stack
        };

        tile.MouseEnter += (_, _) => tile.Background = new SolidColorBrush(bgHover);
        tile.MouseLeave += (_, _) => tile.Background = new SolidColorBrush(bgNormal);
        tile.MouseLeftButtonUp += (_, e) => { e.Handled = true; onClick(); };
        return tile;
    }

    private static Border CreateSegmentTabButton(string iconData, string text, bool active, Action onClick)
    {
        var fg = active ? TextPrimary : TextMuted;
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        row.Children.Add(CreateVectorIcon(iconData, fg, 13, new Thickness(0, 0, 5, 0)));
        row.Children.Add(new TextBlock
        {
            Text = text,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(fg),
            VerticalAlignment = VerticalAlignment.Center
        });

        var bgNormal = active ? Color.FromArgb(40, 255, 255, 255) : Colors.Transparent;
        var btn = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(6, 5.5, 6, 5.5),
            Background = new SolidColorBrush(bgNormal),
            Cursor = Cursors.Hand,
            Child = row
        };

        if (!active)
        {
            btn.MouseEnter += (_, _) => btn.Background = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255));
            btn.MouseLeave += (_, _) => btn.Background = new SolidColorBrush(Colors.Transparent);
        }

        btn.MouseLeftButtonUp += (_, e) => { e.Handled = true; onClick(); };
        return btn;
    }

    private static Border CreateVerticalTrickTile(string iconData, string label, bool active, Action onClick, Thickness margin)
    {
        var accent = Color.FromRgb(165, 180, 252);
        var bgNormal = active ? Color.FromArgb(56, 99, 102, 241) : TileBg;
        var bgHover = active ? Color.FromArgb(74, 99, 102, 241) : TileHoverBg;
        var borderCol = active ? Color.FromArgb(135, 129, 140, 248) : TileBorder;
        var fg = active ? accent : TextPrimary;

        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(CreateVectorIcon(iconData, fg, 15, new Thickness(0, 0, 0, 4)));
        stack.Children.Add(new TextBlock
        {
            Text = label,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 10.5,
            FontWeight = FontWeights.Medium,
            Foreground = new SolidColorBrush(fg),
            HorizontalAlignment = HorizontalAlignment.Center
        });

        var tile = new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(3, 7, 3, 7),
            Margin = margin,
            Background = new SolidColorBrush(bgNormal),
            BorderBrush = new SolidColorBrush(borderCol),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            Child = stack
        };

        tile.MouseEnter += (_, _) => tile.Background = new SolidColorBrush(bgHover);
        tile.MouseLeave += (_, _) => tile.Background = new SolidColorBrush(bgNormal);
        tile.MouseLeftButtonUp += (_, e) => { e.Handled = true; onClick(); };
        return tile;
    }

    private static Border CreateFormationChip(string label, bool active, Action onClick)
    {
        var bgNormal = active ? Color.FromArgb(54, 56, 189, 248) : TileBg;
        var bgHover = active ? Color.FromArgb(72, 56, 189, 248) : TileHoverBg;
        var borderCol = active ? Color.FromArgb(135, 56, 189, 248) : TileBorder;
        var fg = active ? Color.FromRgb(186, 230, 253) : TextPrimary;

        var chip = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(6, 6, 6, 6),
            Background = new SolidColorBrush(bgNormal),
            BorderBrush = new SolidColorBrush(borderCol),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            Child = new TextBlock
            {
                Text = label,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(fg),
                HorizontalAlignment = HorizontalAlignment.Center
            }
        };

        chip.MouseEnter += (_, _) => chip.Background = new SolidColorBrush(bgHover);
        chip.MouseLeave += (_, _) => chip.Background = new SolidColorBrush(bgNormal);
        chip.MouseLeftButtonUp += (_, e) => { e.Handled = true; onClick(); };
        return chip;
    }

    private static Border CreateCompactHeaderPill(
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
            ? Color.FromArgb((byte)Math.Min(255, accentTint.Value.A + 28), accentTint.Value.R, accentTint.Value.G, accentTint.Value.B)
            : TileHoverBg;

        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(CreateVectorIcon(iconData, fg, 11.5, new Thickness(0, 0, 4, 0)));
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

        pill.MouseEnter += (_, _) => pill.Background = new SolidColorBrush(bgHover);
        pill.MouseLeave += (_, _) => pill.Background = new SolidColorBrush(bgNormal);
        pill.MouseLeftButtonUp += (_, e) => { e.Handled = true; onClick(); };
        return pill;
    }

    private static Border CreateIconOnlyButton(string iconData, Color fg, string tooltip, Action onClick, Thickness? margin = null)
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
            Child = CreateVectorIcon(iconData, fg, 12)
        };

        btn.MouseEnter += (_, _) => btn.Background = new SolidColorBrush(TileHoverBg);
        btn.MouseLeave += (_, _) => btn.Background = new SolidColorBrush(Colors.Transparent);
        btn.MouseLeftButtonUp += (_, e) => { e.Handled = true; onClick(); };
        return btn;
    }

    private static Border CreateStepperButton(string symbol, Action onClick)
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

        btn.MouseEnter += (_, _) => btn.Background = new SolidColorBrush(Color.FromArgb(55, 255, 255, 255));
        btn.MouseLeave += (_, _) => btn.Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
        btn.MouseLeftButtonUp += (_, e) => { e.Handled = true; onClick(); };
        return btn;
    }

    private static Border CreateRadialSubPill(string? iconData, string label, bool active, Action onClick)
    {
        var accent = Color.FromRgb(165, 180, 252);
        var fg = active ? accent : TextPrimary;
        var bgNormal = active ? Color.FromArgb(54, 99, 102, 241) : Colors.Transparent;
        var bgHover = active ? Color.FromArgb(72, 99, 102, 241) : TileHoverBg;

        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (!string.IsNullOrEmpty(iconData))
            row.Children.Add(CreateVectorIcon(iconData, fg, 13, new Thickness(0, 0, 5, 0)));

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

        pill.MouseEnter += (_, _) => pill.Background = new SolidColorBrush(bgHover);
        pill.MouseLeave += (_, _) => pill.Background = new SolidColorBrush(bgNormal);
        pill.MouseLeftButtonUp += (_, e) => { e.Handled = true; onClick(); };
        return pill;
    }

    private static Border CreateSkinSwatchDot(PetSkin skin, bool selected, Action onClick, double size = 20)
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
        ring.MouseLeftButtonUp += (_, e) => { e.Handled = true; onClick(); };
        return ring;
    }

    private static Border CreateVerticalDivider() => new()
    {
        Width = 1,
        Height = 16,
        Margin = new Thickness(6, 0, 6, 0),
        Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
        VerticalAlignment = VerticalAlignment.Center
    };

    // =========================================================================
    // VECTOR ICON FACTORY (Pure WPF Path — crisp at every DPI, zero emoji!)
    // =========================================================================
    private static UIElement CreateVectorIcon(string pathData, Color color, double size, Thickness? margin = null)
    {
        var path = new Path
        {
            Data = Geometry.Parse(pathData),
            Stroke = new SolidColorBrush(color),
            StrokeThickness = 2.0,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Width = 24,
            Height = 24,
            Stretch = Stretch.Uniform
        };

        return new Viewbox
        {
            Width = size,
            Height = size,
            Margin = margin ?? new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = path
        };
    }

    // 24x24 Lucide-style clean vector path geometries
    private const string IconSlingshot = "M5,4 L10,11 L10,20 M19,4 L14,11 M6.5,6.5 Q12,9.5 17.5,6.5";
    private const string IconSpark = "M12,3 L13.9,8.1 L19,10 L13.9,11.9 L12,17 L10.1,11.9 L5,10 L10.1,8.1 Z M19,15 L19.8,17.2 L22,18 L19.8,18.8 L19,21 L18.2,18.8 L16,18 L18.2,17.2 Z";
    private const string IconPaw = "M7,9 A1.6,1.6 0 1 1 6.99,9 M12,6.5 A1.6,1.6 0 1 1 11.99,6.5 M17,9 A1.6,1.6 0 1 1 16.99,9 M7.5,16.5 C7.5,13.5 9.5,11.5 12,11.5 C14.5,11.5 16.5,13.5 16.5,16.5 C16.5,18 15.3,19 13.8,19 C13,19 12.5,18.6 12,18.6 C11.5,18.6 11,19 10.2,19 C8.7,19 7.5,18 7.5,16.5 Z";
    private const string IconRecall = "M3,12 A9,9 0 1 0 6,5.3 L3,8 M3,3 L3,8 L8,8";
    private const string IconPalette = "M12,2 A10,10 0 1 0 12,22 C13.5,22 14.3,21 14.3,19.9 C14.3,19.2 14,18.7 13.6,18.2 C13.2,17.8 13,17.3 13,16.7 C13,15.6 13.9,14.7 15,14.7 L17.4,14.7 A4.6,4.6 0 0 0 22,10.1 C22,5.6 17.5,2 12,2 Z";
    private const string IconPin = "M12,17 L12,22 M8,4 L16,4 M9,4 L9,10.5 L6,14 L6,16 L18,16 L18,14 L15,10.5 L15,4";
    private const string IconClose = "M18,6 L6,18 M6,6 L18,18";
    private const string IconTower = "M12,4 A2.3,2.3 0 1 0 12,8.6 A2.3,2.3 0 1 0 12,4 M12,9.2 A2.9,2.9 0 1 0 12,15 A2.9,2.9 0 1 0 12,9.2 M12,15.4 A3.5,3.5 0 1 0 12,22.4 A3.5,3.5 0 1 0 12,15.4";
    private const string IconBowling = "M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 M9.5,9.5 L9.6,9.5 M14.5,9.5 L14.6,9.5 M12,13 L12.1,13";
    private const string IconEye = "M2,12 C5,7 8.5,6 12,6 C15.5,6 19,7 22,12 C19,17 15.5,18 12,18 C8.5,18 5,17 2,12 Z M12,9.2 A2.8,2.8 0 1 0 12,14.8 A2.8,2.8 0 1 0 12,9.2";
    private const string IconMoon = "M20.5,13.5 A8.5,8.5 0 1 1 10.5,3.5 A6.8,6.8 0 0 0 20.5,13.5 Z";
    private const string IconWheel = "M4,18 A8,8 0 0 1 20,18 M12,10 L12,6 M6.3,12.3 L3.5,9.5 M17.7,12.3 L20.5,9.5";
    private const string IconCard = "M4,6 C4,4.9 4.9,4 6,4 L18,4 C19.1,4 20,4.9 20,6 L20,18 C20,19.1 19.1,20 18,20 L6,20 C4.9,20 4,19.1 4,18 Z M4,10 L20,10";

    // =========================================================================
    // ANIMATIONS & EFFECTS
    // =========================================================================
    private static void AnimatePopIn(UIElement element)
    {
        var scale = new ScaleTransform(0.92, 0.92);
        element.RenderTransform = scale;
        element.Opacity = 0.0;

        var dur = TimeSpan.FromMilliseconds(165);
        var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };

        scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.92, 1.0, dur) { EasingFunction = ease });
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.92, 1.0, dur) { EasingFunction = ease });
        element.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, dur) { EasingFunction = ease });
    }

    private static void AnimateScale(UIElement element, double target)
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

    private static DropShadowEffect CreateDeepShadow() => new()
    {
        BlurRadius = 22,
        ShadowDepth = 6,
        Opacity = 0.36,
        Color = Colors.Black
    };
}
