using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Headless tests for RiggingCanvasController handle hit-testing, normalized drag updates,
/// palette hex validation, and zoom/pan viewport transforms.
/// </summary>
public sealed class RiggingCanvasControllerTests
{
    [Fact]
    public void Dragging_pivot_and_eye_handles_updates_normalized_rig_coordinates()
    {
        var controller = new RiggingCanvasController(new CharacterRigConfig(), new PartSplitBounds());
        var imageRect = new SKRect(100f, 50f, 300f, 250f);

        controller.DragHandle(RigHandleKind.NeckPivot, 200f, 170f, imageRect);
        controller.DragHandle(RigHandleKind.TailPivot, 250f, 210f, imageRect);
        controller.DragHandle(RigHandleKind.EarLeftPivot, 140f, 100f, imageRect);
        controller.DragHandle(RigHandleKind.MainLeftEyeCenter, 160f, 130f, imageRect);
        controller.DragHandle(RigHandleKind.MainLeftEyeRadius, 180f, 146f, imageRect);

        Assert.Equal(0.50, controller.RigConfig.NeckPivotX, precision: 3);
        Assert.Equal(0.60, controller.RigConfig.NeckPivotY, precision: 3);
        Assert.Equal(0.75, controller.RigConfig.TailPivotX, precision: 3);
        Assert.Equal(0.80, controller.RigConfig.TailPivotY, precision: 3);
        Assert.Equal(0.20, controller.RigConfig.EarLeftPivotX, precision: 3);
        Assert.Equal(0.25, controller.RigConfig.EarLeftPivotY, precision: 3);
        Assert.Equal(0.30, controller.RigConfig.MainLeftEyeX, precision: 3);
        Assert.Equal(0.40, controller.RigConfig.MainLeftEyeY, precision: 3);
        Assert.Equal(0.10, controller.RigConfig.MainEyeRx, precision: 3);
        Assert.Equal(0.08, controller.RigConfig.MainEyeRy, precision: 3);

        RigHandleKind hit = controller.HitTestHandle(200f, 170f, imageRect);
        Assert.Equal(RigHandleKind.NeckPivot, hit);
    }

    [Fact]
    public void Dragging_split_handles_updates_normalized_split_bounds_with_safe_clamping()
    {
        var controller = new RiggingCanvasController(new CharacterRigConfig(), new PartSplitBounds());
        var imageRect = new SKRect(0f, 0f, 200f, 200f);

        controller.DragHandle(RigHandleKind.SplitHeadBottomY, 100f, 120f, imageRect);
        controller.DragHandle(RigHandleKind.SplitEarBottomY, 100f, 50f, imageRect);
        controller.DragHandle(RigHandleKind.SplitLeftEarRightX, 76f, 20f, imageRect);
        controller.DragHandle(RigHandleKind.SplitRightEarLeftX, 124f, 20f, imageRect);
        controller.DragHandle(RigHandleKind.SplitTailX, 150f, 160f, imageRect);

        Assert.Equal(0.60, controller.SplitBounds.HeadBottomY, precision: 3);
        Assert.Equal(0.25, controller.SplitBounds.EarBottomY, precision: 3);
        Assert.Equal(0.38, controller.SplitBounds.LeftEarRightX, precision: 3);
        Assert.Equal(0.62, controller.SplitBounds.RightEarLeftX, precision: 3);
        Assert.Equal(0.75, controller.SplitBounds.TailSplitX, precision: 3);

        // Attempt to drag EarBottomY past HeadBottomY: must remain safely above HeadBottomY.
        controller.DragHandle(RigHandleKind.SplitEarBottomY, 100f, 180f, imageRect);
        Assert.True(controller.SplitBounds.EarBottomY < controller.SplitBounds.HeadBottomY);
    }

    [Fact]
    public void Updating_palette_colors_normalizes_valid_hex_and_keeps_previous_on_invalid()
    {
        var controller = new RiggingCanvasController(new CharacterRigConfig(), new PartSplitBounds());

        controller.UpdatePalette("#2b2420", "#45b060", "#111115", "#ff90a4");
        Assert.Equal("#2B2420", controller.RigConfig.EyelidColorHex);
        Assert.Equal("#45B060", controller.RigConfig.IrisColorHex);
        Assert.Equal("#111115", controller.RigConfig.PupilColorHex);
        Assert.Equal("#FF90A4", controller.RigConfig.BlushColorHex);

        controller.UpdatePalette("invalid", "#123456", "", "#ABCDEF");
        Assert.Equal("#2B2420", controller.RigConfig.EyelidColorHex);
        Assert.Equal("#123456", controller.RigConfig.IrisColorHex);
        Assert.Equal("#111115", controller.RigConfig.PupilColorHex);
        Assert.Equal("#ABCDEF", controller.RigConfig.BlushColorHex);
    }

    [Fact]
    public void Zoom_and_pan_transform_image_rect_and_reset_restores_defaults()
    {
        var controller = new RiggingCanvasController(new CharacterRigConfig(), new PartSplitBounds());
        SKRect baseRect = controller.ComputeImageRect(600f, 400f, 200, 200);

        controller.ZoomBy(2.0);
        controller.PanBy(30f, -20f);
        SKRect transformed = controller.ComputeImageRect(600f, 400f, 200, 200);

        Assert.Equal(baseRect.Width * 2f, transformed.Width, precision: 1);
        Assert.Equal(baseRect.Height * 2f, transformed.Height, precision: 1);

        controller.ResetView();
        SKRect reset = controller.ComputeImageRect(600f, 400f, 200, 200);
        Assert.Equal(baseRect.Width, reset.Width, precision: 1);
        Assert.Equal(baseRect.Left, reset.Left, precision: 1);
    }
}
