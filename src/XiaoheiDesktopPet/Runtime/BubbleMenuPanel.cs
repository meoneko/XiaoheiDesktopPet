using System.Windows.Controls;
using System.Windows.Media.Animation;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;

namespace XiaoheiDesktopPet.Runtime;

/// <summary>
/// Modern, context-activated overlay menu for XiaoheiDesktopPet supporting two switchable styles:
/// 1. Neko Glass Card — cohesive frosted glass companion card with inline tabs & 1-click skin swatches.
/// 2. Radial Cat Wheel — game-inspired semi-circular arc of vector orbs framing the pet's head.
/// Stays completely hidden until activated (right-click on a pet or via system tray) and auto-dismisses
/// on outside click or Esc. Built 100% with pure WPF vector paths (zero external dependencies).
/// </summary>
public sealed class BubbleMenuPanel : Canvas
{
    private readonly SettingsStore _settings;
    private readonly BubbleCard _card;
    private readonly BubbleWheel _wheel;

    private FrameworkElement? _activeContainer;
    private FrameworkElement? _radialSubBar;

    private Point _anchorPoint;
    private double _lastStageWidth = 1280;
    private double _lastStageHeight = 720;
    private bool _isOpen;

    public bool IsMenuOpen => _isOpen;

    public event Action? SettingsRequested;

    public BubbleMenuPanel(PetWorld world, SettingsStore settings)
    {
        _settings = settings;
        var actions = new BubbleMenuActions(world, settings, HideMenu, () => SettingsRequested?.Invoke());
        _card = new BubbleCard(world, settings, actions, Redraw);
        _wheel = new BubbleWheel(world, settings, actions, Redraw);
        settings.Changed += OnSettingsChanged;

        Visibility = Visibility.Collapsed;
        Background = null; // Empty canvas pixels remain 100% click-through
    }

    private void OnSettingsChanged(PetSettings previous, PetSettings current)
    {
        bool styleChanged = current.MenuStyle != previous.MenuStyle;
        if (styleChanged)
        {
            _wheel.CloseBar();
        }

        if (_isOpen)
        {
            RebuildMenu(animate: styleChanged);
        }
    }

    public void ShowNear(Point petAnchor, double stageWidth, double stageHeight)
    {
        _anchorPoint = petAnchor;
        _lastStageWidth = stageWidth;
        _lastStageHeight = stageHeight;
        _wheel.CloseBar();
        _isOpen = true;
        Visibility = Visibility.Visible;
        RebuildMenu(animate: true);
    }

    public void HideMenu()
    {
        if (!_isOpen)
            return;

        _isOpen = false;
        _wheel.CloseBar();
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

    private void Redraw() => RebuildMenu(animate: false);

    private void RebuildMenu(bool animate)
    {
        Children.Clear();
        _activeContainer = null;
        _radialSubBar = null;

        if (_settings.Current.MenuStyle == BubbleMenuStyle.NekoGlassCard)
        {
            ShowCard(animate);
        }
        else
        {
            ShowWheel(animate);
        }
    }

    private void ShowCard(bool animate)
    {
        Border card = _card.Build();
        card.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double cardW = card.DesiredSize.Width;
        double cardH = card.DesiredSize.Height;

        double left = Math.Clamp(_anchorPoint.X - cardW * 0.5, 14, Math.Max(14, _lastStageWidth - cardW - 14));
        double top = Math.Clamp(_anchorPoint.Y - cardH - 54, 16, Math.Max(16, _lastStageHeight - cardH - 64));
        Place(card, left, top, animate);
        _activeContainer = card;
    }

    private void ShowWheel(bool animate)
    {
        const double wheelW = BubbleWheel.Width;
        const double wheelH = BubbleWheel.Height;
        double wheelLeft = Math.Clamp(_anchorPoint.X - wheelW * 0.5, 16, Math.Max(16, _lastStageWidth - wheelW - 16));
        double wheelTop = Math.Clamp(_anchorPoint.Y - wheelH - 18, 62, Math.Max(62, _lastStageHeight - wheelH - 54));
        Canvas wheel = _wheel.Build();
        Place(wheel, wheelLeft, wheelTop, animate);
        _activeContainer = wheel;

        if (_wheel.BuildOpenBar() is { } bar)
        {
            bar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double barW = bar.DesiredSize.Width;
            double barLeft = Math.Clamp(wheelLeft + (wheelW - barW) * 0.5, 14, Math.Max(14, _lastStageWidth - barW - 14));
            double barTop = Math.Max(12, wheelTop - bar.DesiredSize.Height - 8);
            Place(bar, barLeft, barTop, animate: true);
            _radialSubBar = bar;
        }
    }

    private void Place(FrameworkElement element, double left, double top, bool animate)
    {
        SetLeft(element, left);
        SetTop(element, top);
        Children.Add(element);
        if (animate)
        {
            AnimatePopIn(element);
        }
    }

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
}
