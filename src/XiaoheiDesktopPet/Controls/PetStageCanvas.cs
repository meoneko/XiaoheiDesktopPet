using XiaoheiDesktopPet.Engine;

namespace XiaoheiDesktopPet.Controls;

/// <summary>
/// Full-screen transparent WPF rendering surface for the pet troupe.
/// Implements selective <see cref="HitTestCore"/> so empty desktop pixels stay 100% click-through
/// while pets remain fully interactive.
/// </summary>
public sealed class PetStageCanvas : FrameworkElement
{
    public PetWorld World { get; }
    private readonly PetRenderer _renderer = new();

    public PetStageCanvas(PetWorld world)
    {
        World = world;
        Focusable = false;
        IsHitTestVisible = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        double dpiScale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        _renderer.Render(drawingContext, World, dpiScale);
    }

    protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters)
    {
        // Keep receiving pointer events during active drag/slingshot or when hovering any pet.
        if (World.ActivePet != null || World.HitTestPet(hitTestParameters.HitPoint) != null)
        {
            return new PointHitTestResult(this, hitTestParameters.HitPoint);
        }

        // Returning null lets Windows pass clicks directly through to Excel, Chrome, VS Code, etc.!
        return null;
    }
}
