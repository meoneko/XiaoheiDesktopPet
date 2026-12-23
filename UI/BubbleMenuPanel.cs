using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.UI;

/// <summary>
/// Context-activated pastel pill menu styled after the reference screenshot.
/// Stays completely hidden until explicitly activated (right-click on a pet or tray menu),
/// lays out pills cleanly without overlap, and auto-dismisses when clicking outside or pressing Esc.
/// </summary>
public sealed class BubbleMenuPanel : Canvas
{
    private enum SubMenuKind { None, Tricks, Squad, Skins }

    private readonly PetWorld _world;
    private readonly Func<bool> _getWalkInsideTaskbar;
    private readonly Action<bool> _setWalkInsideTaskbar;
    private readonly StackPanel _subMenuStack;
    private readonly Border _subMenuContainer;

    private StackPanel? _menuRoot;
    private SubMenuKind _openSubMenu = SubMenuKind.None;
    private Point _anchorPoint;
    private double _lastStageWidth = 1280;
    private double _lastStageHeight = 720;
    private bool _isOpen;

    public bool IsMenuOpen => _isOpen;

    public event Action? CloseRequested;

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

        _subMenuStack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(4)
        };

        _subMenuContainer = new Border
        {
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(6, 5, 6, 5),
            Background = new SolidColorBrush(Color.FromArgb(245, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(95, 120, 115, 145)),
            BorderThickness = new Thickness(1),
            Child = _subMenuStack,
            Visibility = Visibility.Collapsed,
            Effect = CreateSoftShadow()
        };
    }

    public void ShowNear(Point petAnchor, double stageWidth, double stageHeight)
    {
        _anchorPoint = petAnchor;
        _lastStageWidth = stageWidth;
        _lastStageHeight = stageHeight;
        _openSubMenu = SubMenuKind.None;
        _isOpen = true;
        Visibility = Visibility.Visible;
        RebuildMainPills();
    }

    public void HideMenu()
    {
        if (!_isOpen)
            return;
        _isOpen = false;
        _openSubMenu = SubMenuKind.None;
        Visibility = Visibility.Collapsed;
        Children.Clear();
        _menuRoot = null;
    }

    /// <summary>
    /// Checks whether a point in stage DIPs falls inside any visible bubble pill or open submenu.
    /// Used by MainWindow to close the menu cleanly when clicking anywhere outside it.
    /// </summary>
    public bool IsPointInsideMenu(Point p)
    {
        if (!_isOpen)
            return false;

        if (_menuRoot != null && IsInsideElement(_menuRoot, p, margin: 14))
            return true;

        if (_subMenuContainer.Visibility == Visibility.Visible && IsInsideElement(_subMenuContainer, p, margin: 10))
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

    private void RebuildMainPills()
    {
        Children.Clear();

        // Two neat, non-overlapping staggered rows inspired by the reference screenshot
        var row1 = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(18, 0, 0, 14)
        };

        string slingLabel = _world.SlingshotModeArmed ? "🏹 Súng cao su (BẬT)" : "🏹 Súng cao su";
        row1.Children.Add(CreateBubblePill(
            slingLabel,
            "Shift+Kéo",
            Color.FromArgb(242, 255, 198, 198),
            Color.FromRgb(120, 34, 42),
            () =>
            {
                _world.ToggleSlingshotMode();
                HideMenu();
            }));

        row1.Children.Add(CreateBubblePill(
            "✨ Biến trò ›",
            null,
            Color.FromArgb(242, 244, 241, 206),
            Color.FromRgb(82, 74, 34),
            () => ToggleSubMenu(SubMenuKind.Tricks)));

        row1.Children.Add(CreateMiniActionButton(
            "✕",
            Color.FromArgb(230, 248, 248, 252),
            Color.FromRgb(90, 90, 105),
            () =>
            {
                HideMenu();
                CloseRequested?.Invoke();
            },
            margin: new Thickness(6, 0, 0, 0)));

        var row2 = new StackPanel
        {
            Orientation = Orientation.Horizontal
        };

        row2.Children.Add(CreateBubblePill(
            $"🐾 Đội hình ({_world.MiniBlobCount}) ›",
            null,
            Color.FromArgb(242, 212, 236, 252),
            Color.FromRgb(34, 78, 118),
            () => ToggleSubMenu(SubMenuKind.Squad)));

        row2.Children.Add(CreateBubblePill(
            "📣 Gọi về",
            "Đúp chuột",
            Color.FromArgb(242, 224, 244, 226),
            Color.FromRgb(36, 98, 60),
            () =>
            {
                _world.RecallAll();
                HideMenu();
            }));

        row2.Children.Add(CreateBubblePill(
            $"🎨 {_world.CurrentSkin.Name} ›",
            null,
            Color.FromArgb(242, 236, 224, 252),
            Color.FromRgb(78, 48, 122),
            () => ToggleSubMenu(SubMenuKind.Skins)));

        _menuRoot = new StackPanel
        {
            Orientation = Orientation.Vertical,
            RenderTransformOrigin = new Point(0.5, 0.8)
        };
        _menuRoot.Children.Add(row1);
        _menuRoot.Children.Add(row2);

        // Measure first so we can position cleanly WITHOUT covering the pet!
        _menuRoot.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double menuW = Math.Max(380, _menuRoot.DesiredSize.Width);
        double menuH = Math.Max(108, _menuRoot.DesiredSize.Height);

        bool openLeft = _anchorPoint.X > _lastStageWidth * 0.48;
        double left = openLeft
            ? _anchorPoint.X - menuW - 58
            : _anchorPoint.X + 58;
        left = Math.Clamp(left, 14, Math.Max(14, _lastStageWidth - menuW - 14));

        // Keep comfortably above the taskbar so every shortcut badge is crisp and unobstructed
        double top = Math.Clamp(_anchorPoint.Y - menuH - 18, 64, Math.Max(64, _lastStageHeight - menuH - 64));

        SetLeft(_menuRoot, left);
        SetTop(_menuRoot, top);
        Children.Add(_menuRoot);

        _subMenuContainer.Visibility = Visibility.Collapsed;
        Children.Add(_subMenuContainer);

        AnimatePopIn(_menuRoot);
    }

    private void ToggleSubMenu(SubMenuKind kind)
    {
        if (_openSubMenu == kind)
        {
            _openSubMenu = SubMenuKind.None;
            _subMenuContainer.Visibility = Visibility.Collapsed;
            return;
        }

        _openSubMenu = kind;
        _subMenuStack.Children.Clear();

        switch (kind)
        {
            case SubMenuKind.Tricks:
                AddSubPill("🗼 Xếp tháp", () => { _world.SetFormation(FormationMode.TowerStack); HideMenu(); });
                AddSubPill("🎳 Bowling", () => { _world.SetFormation(FormationMode.BowlingGame); HideMenu(); });
                AddSubPill("💥 Hợp thể", () =>
                {
                    var next = _world.CurrentFormation == FormationMode.MegaMerged
                        ? FormationMode.FreeRoam
                        : FormationMode.MegaMerged;
                    _world.SetFormation(next);
                    HideMenu();
                });
                AddSubPill("👀 Ló đầu", () => { _world.SetFormation(FormationMode.PeekSquad); HideMenu(); });
                AddSubPill("💤 Ngủ trưa", () => { _world.TriggerNapTime(); HideMenu(); });
                break;

            case SubMenuKind.Squad:
                AddSubPill("🚶 Diễu hành", () => { _world.SetFormation(FormationMode.ParadeLine); HideMenu(); });
                AddSubPill("🪐 Quỹ đạo", () => { _world.SetFormation(FormationMode.OrbitRing); HideMenu(); });
                AddSubPill("🌿 Tự do", () => { _world.SetFormation(FormationMode.FreeRoam); HideMenu(); });
                bool insideTaskbar = _getWalkInsideTaskbar();
                AddSubPill(insideTaskbar ? "⬆️ Mép trên Taskbar" : "📌 Ngồi trên Taskbar", () =>
                {
                    _setWalkInsideTaskbar(!insideTaskbar);
                    HideMenu();
                });
                AddSubPill("− Bớt bé", () =>
                {
                    _world.SetMiniBlobCount(_world.MiniBlobCount - 1);
                    ShowNear(_anchorPoint, _lastStageWidth, _lastStageHeight);
                });
                AddSubPill("+ Thêm bé", () =>
                {
                    _world.SetMiniBlobCount(_world.MiniBlobCount + 1);
                    ShowNear(_anchorPoint, _lastStageWidth, _lastStageHeight);
                });
                break;

            case SubMenuKind.Skins:
                for (int i = 0; i < PetSkin.BuiltInSkins.Count; i++)
                {
                    int skinIdx = i;
                    var skin = PetSkin.BuiltInSkins[i];
                    AddSkinSwatchButton(skin, skinIdx == _world.CurrentSkinIndex, () =>
                    {
                        _world.SelectSkin(skinIdx);
                        HideMenu();
                    });
                }
                break;
        }

        _subMenuContainer.Visibility = Visibility.Visible;
        _subMenuContainer.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double subW = _subMenuContainer.DesiredSize.Width;
        double subH = _subMenuContainer.DesiredSize.Height;

        double menuLeft = _menuRoot != null ? GetLeft(_menuRoot) : 16;
        double menuTop = _menuRoot != null ? GetTop(_menuRoot) : 64;

        SetLeft(_subMenuContainer, Math.Clamp(menuLeft, 12, Math.Max(12, _lastStageWidth - subW - 12)));
        SetTop(_subMenuContainer, Math.Max(12, menuTop - subH - 10));
    }

    private void AddSubPill(string label, Action onClick)
    {
        var btn = CreateMiniActionButton(label, Color.FromRgb(245, 247, 252), Color.FromRgb(42, 46, 58), onClick, new Thickness(3, 0, 3, 0));
        _subMenuStack.Children.Add(btn);
    }

    private void AddSkinSwatchButton(PetSkin skin, bool selected, Action onClick)
    {
        var swatch = new Border
        {
            Width = 14,
            Height = 14,
            CornerRadius = new CornerRadius(7),
            Background = new SolidColorBrush(skin.BodyColor),
            BorderBrush = new SolidColorBrush(skin.OutlineColor),
            BorderThickness = new Thickness(1.5),
            Margin = new Thickness(0, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center
        };

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(swatch);
        row.Children.Add(new TextBlock
        {
            Text = skin.Name.Split(' ')[0],
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11.5,
            FontWeight = selected ? FontWeights.Bold : FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(38, 38, 48)),
            VerticalAlignment = VerticalAlignment.Center
        });

        var pill = new Border
        {
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(8, 5, 9, 5),
            Margin = new Thickness(3, 0, 3, 0),
            Background = new SolidColorBrush(selected ? Color.FromRgb(234, 224, 255) : Color.FromRgb(246, 246, 250)),
            BorderBrush = new SolidColorBrush(selected ? Color.FromRgb(126, 92, 210) : Color.FromArgb(70, 120, 120, 140)),
            BorderThickness = new Thickness(selected ? 1.5 : 1.0),
            Cursor = Cursors.Hand,
            Child = row
        };

        pill.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };

        _subMenuStack.Children.Add(pill);
    }

    private static UIElement CreateBubblePill(string text, string? shortcutBadge, Color bgColor, Color fgColor, Action onClick)
    {
        var root = new Grid
        {
            Margin = new Thickness(0, 0, 10, 0)
        };

        var mainBorder = new Border
        {
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(14, 9, 14, 9),
            Background = new SolidColorBrush(bgColor),
            BorderBrush = new SolidColorBrush(Color.FromArgb(165, 255, 255, 255)),
            BorderThickness = new Thickness(1.5),
            Cursor = Cursors.Hand,
            Effect = CreateSoftShadow(),
            Child = new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(fgColor)
            }
        };

        mainBorder.MouseEnter += (_, _) => mainBorder.Opacity = 0.90;
        mainBorder.MouseLeave += (_, _) => mainBorder.Opacity = 1.0;
        mainBorder.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };

        root.Children.Add(mainBorder);

        if (!string.IsNullOrEmpty(shortcutBadge))
        {
            var badge = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(6, 1, 6, 1),
                Background = new SolidColorBrush(Color.FromArgb(248, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(75, 70, 82)),
                BorderThickness = new Thickness(1.2),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 6, -10),
                IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = shortcutBadge,
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(45, 42, 52))
                }
            };
            root.Children.Add(badge);
        }

        return root;
    }

    private static Border CreateMiniActionButton(string text, Color bg, Color fg, Action onClick, Thickness margin)
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(10, 6, 10, 6),
            Margin = margin,
            Background = new SolidColorBrush(bg),
            BorderBrush = new SolidColorBrush(Color.FromArgb(75, 130, 130, 150)),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            Child = new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(fg)
            }
        };

        border.MouseEnter += (_, _) => border.Background = new SolidColorBrush(Color.FromRgb(232, 238, 252));
        border.MouseLeave += (_, _) => border.Background = new SolidColorBrush(bg);
        border.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };

        return border;
    }

    private static void AnimatePopIn(UIElement element)
    {
        var scale = new ScaleTransform(0.92, 0.92);
        element.RenderTransform = scale;
        element.Opacity = 0.0;

        var dur = TimeSpan.FromMilliseconds(150);
        var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };

        scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.92, 1.0, dur) { EasingFunction = ease });
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.92, 1.0, dur) { EasingFunction = ease });
        element.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, dur) { EasingFunction = ease });
    }

    private static DropShadowEffect CreateSoftShadow() => new()
    {
        BlurRadius = 14,
        ShadowDepth = 3,
        Opacity = 0.18,
        Color = Colors.Black
    };
}
