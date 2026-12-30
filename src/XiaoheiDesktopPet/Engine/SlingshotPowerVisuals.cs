namespace XiaoheiDesktopPet.Engine;

/// <summary>
/// Pre-frozen brush and pen set for a quantized slingshot power bucket so aiming allocates zero GDI/WPF objects.
/// </summary>
public sealed class SlingshotPowerVisuals
{
    public Color PowerColor { get; init; }
    public Brush DotBrush { get; init; } = Brushes.White;
    public Pen RingPen { get; init; } = new();
    public Pen BackBandPen { get; init; } = new();
    public Pen FrontBandPen { get; init; } = new();
}
