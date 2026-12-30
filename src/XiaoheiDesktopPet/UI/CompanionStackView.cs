using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.UI;

// Retained visuals, so a moving cat only moves them. Nothing here listens to the hub: it changes only when the
// stage draws, which Game Guard paces.
public sealed class CompanionStackView : FrameworkElement
{
    private const double Spacing = 4;
    private const int Places = CompanionStack.Capacity + 1;

    private readonly CompanionStack _stack;
    private readonly DrawingVisual[] _visuals = new DrawingVisual[Places];
    private readonly Drawn?[] _drawn = new Drawn?[Places];
    private readonly double[] _widths = new double[Places];
    private readonly Rect[] _areas = new Rect[Places];
    private IReadOnlyList<MonitorFloorBand> _screens = Array.Empty<MonitorFloorBand>();
    private CompanionStackSide _side;
    private double _pixelsPerDip;
    private int _shown;

    public int BuildCount { get; private set; }

    // Around every badge shown, for what has to keep clear of them.
    public Rect ShownBounds { get; private set; } = Rect.Empty;

    public CompanionStackView(CompanionStack stack)
    {
        _stack = stack;
        IsHitTestVisible = false;
        for (int index = 0; index < Places; index++)
        {
            _visuals[index] = new DrawingVisual();
            AddVisualChild(_visuals[index]);
        }
    }

    public void UseScreens(IReadOnlyList<MonitorFloorBand> screens) => _screens = screens;

    public void Follow(PetWorld world, double pixelsPerDip)
        => Follow(
            CompanionStackPlacement.CatArea(world), world.MainCat.X,
            CompanionStackPlacement.ScreenOf(world, _screens), pixelsPerDip);

    public void Follow(Rect cat, double catX, Rect screen, double pixelsPerDip)
    {
        if (pixelsPerDip != _pixelsPerDip)
        {
            _pixelsPerDip = pixelsPerDip;
            Array.Clear(_drawn);
        }

        Build();
        Move(cat, catX, screen);
    }

    public bool Covers(Point point)
    {
        for (int index = 0; index < _shown; index++)
        {
            if (_areas[index].Contains(point))
            {
                return true;
            }
        }

        return false;
    }

    public Rect[] ShownAreas() => _areas[.._shown];

    protected override int VisualChildrenCount => Places;

    protected override Visual GetVisualChild(int index) => _visuals[index];

    private void Build()
    {
        int badges = _stack.Badges.Count;
        _shown = badges + (_stack.HiddenCount > 0 ? 1 : 0);
        for (int index = 0; index < Places; index++)
        {
            Drawn? wanted = null;
            if (index < badges)
            {
                CompanionSession session = _stack.Badges[index];
                wanted = new Drawn(session.Source, session.Project, session.State, _stack.IsHighlighted(session), 0);
            }
            else if (index < _shown)
            {
                wanted = new Drawn(string.Empty, string.Empty, default, false, _stack.HiddenCount);
            }

            if (wanted == _drawn[index])
            {
                continue;
            }

            _drawn[index] = wanted;
            using DrawingContext dc = _visuals[index].RenderOpen();
            if (wanted == null)
            {
                continue;
            }

            BuildCount++;
            _widths[index] = index < badges
                ? CompanionBadgePainter.Paint(dc, _stack.Badges[index], wanted.Value.IsHighlighted, _pixelsPerDip)
                : CompanionBadgePainter.PaintCount(dc, _stack.HiddenCount, _pixelsPerDip);
        }
    }

    private void Move(Rect cat, double catX, Rect screen)
    {
        if (_shown == 0)
        {
            ShownBounds = Rect.Empty;
            return;
        }

        double widest = 0;
        for (int index = 0; index < _shown; index++)
        {
            widest = Math.Max(widest, _widths[index]);
        }

        var size = new Size(widest, (_shown * (CompanionBadgeLook.Height + Spacing)) - Spacing);
        CompanionStackSpot spot = CompanionStackPlacement.Place(cat, size, screen, _side);
        _side = spot.Side;
        Rect bounds = Rect.Empty;
        for (int index = 0; index < _shown; index++)
        {
            double left = Snap(CompanionStackPlacement.BadgeLeft(spot, catX, _widths[index], screen));
            double top = Snap(spot.Area.Bottom - (index * (CompanionBadgeLook.Height + Spacing))
                - CompanionBadgeLook.Height);
            _visuals[index].Offset = new Vector(left, top);
            _areas[index] = new Rect(left, top, _widths[index], CompanionBadgeLook.Height);
            bounds.Union(_areas[index]);
        }

        ShownBounds = bounds;
    }

    // Whole device pixels, so the text does not shimmer as the cat walks.
    private double Snap(double value) => Math.Round(value * _pixelsPerDip) / _pixelsPerDip;

    private readonly record struct Drawn(
        string Source, string Project, CompanionState State, bool IsHighlighted, int HiddenCount);
}
