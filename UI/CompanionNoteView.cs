using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.UI;

// The one note an agent has up, clear of the cat and its badges. Like the badges, it changes only when the stage
// draws.
public sealed class CompanionNoteView : FrameworkElement
{
    private readonly CompanionCues _cues;
    private readonly DrawingVisual _visual = new();
    private IReadOnlyList<MonitorFloorBand> _screens = Array.Empty<MonitorFloorBand>();
    private CompanionNote? _drawn;
    private Size _size;
    private CompanionStackSide _side;
    private double _pixelsPerDip;

    public int BuildCount { get; private set; }
    public Rect ShownArea { get; private set; } = Rect.Empty;

    public CompanionNoteView(CompanionCues cues)
    {
        _cues = cues;
        IsHitTestVisible = false;
        AddVisualChild(_visual);
    }

    public void UseScreens(IReadOnlyList<MonitorFloorBand> screens) => _screens = screens;

    public void Follow(PetWorld world, double pixelsPerDip, Rect badges)
        => Follow(
            CompanionStackPlacement.CatArea(world), CompanionStackPlacement.ScreenOf(world, _screens),
            pixelsPerDip, badges);

    public void Follow(Rect cat, Rect screen, double pixelsPerDip, Rect badges)
    {
        Build(pixelsPerDip);
        if (_drawn == null)
        {
            ShownArea = Rect.Empty;
            return;
        }

        Rect taken = cat;
        taken.Union(badges);
        CompanionStackSpot spot = CompanionStackPlacement.Place(taken, _size, screen, _side);
        _side = spot.Side;
        double left = Snap(spot.Area.Left);
        double top = Snap(spot.Area.Top);
        _visual.Offset = new Vector(left, top);
        ShownArea = new Rect(left, top, _size.Width, _size.Height);
    }

    public bool Covers(Point point) => ShownArea.Contains(point);

    protected override int VisualChildrenCount => 1;

    protected override Visual GetVisualChild(int index) => _visual;

    private void Build(double pixelsPerDip)
    {
        CompanionNote? note = _cues.Note;
        if ((note == _drawn) && (pixelsPerDip == _pixelsPerDip))
        {
            return;
        }

        _drawn = note;
        _pixelsPerDip = pixelsPerDip;
        using DrawingContext dc = _visual.RenderOpen();
        if (note != null)
        {
            BuildCount++;
            _size = CompanionNotePainter.Paint(dc, note, pixelsPerDip);
        }
    }

    // Whole device pixels, so the text does not shimmer as the cat walks.
    private double Snap(double value) => Math.Round(value * _pixelsPerDip) / _pixelsPerDip;
}
