using SkiaSharp;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Headless Seam 1 tests for SkiaSharp background removal, anti-halo de-fringing,
/// tight bounding-box cropping, and high-quality downscaling.
/// </summary>
public sealed class ImageCleanupServiceTests
{
    private static readonly SKColor SolidWhite = new(255, 255, 255, 255);
    private static readonly SKColor DarkFur = new(34, 32, 40, 255);
    private static readonly SKColor WhiteHaloFringe = new(238, 238, 240, 255);

    [Fact]
    public void Cleanup_removes_solid_white_background_and_preserves_enclosed_white_interior()
    {
        using var source = CreateSyntheticCharacterBitmap(200, 200);
        var service = new ImageCleanupService();
        var options = new ImageCleanupOptions
        {
            CropToContentBounds = false
        };

        using var cleaned = service.Process(source, options);

        Assert.Equal(200, cleaned.Width);
        Assert.Equal(200, cleaned.Height);

        // Verify zero opaque white border pixels around the entire perimeter.
        for (int x = 0; x < cleaned.Width; x++)
        {
            Assert.Equal(0, cleaned.GetPixel(x, 0).Alpha);
            Assert.Equal(0, cleaned.GetPixel(x, cleaned.Height - 1).Alpha);
        }

        for (int y = 0; y < cleaned.Height; y++)
        {
            Assert.Equal(0, cleaned.GetPixel(0, y).Alpha);
            Assert.Equal(0, cleaned.GetPixel(cleaned.Width - 1, y).Alpha);
        }

        // Verify the white halo ring pixel just outside the dark silhouette was cleared.
        SKColor haloSample = cleaned.GetPixel(49, 100);
        Assert.Equal(0, haloSample.Alpha);

        // Verify the dark silhouette body remains opaque.
        SKColor furSample = cleaned.GetPixel(65, 100);
        Assert.Equal(255, furSample.Alpha);
        Assert.InRange(furSample.Red, 20, 50);

        // Verify the enclosed white eye sclera inside the dark silhouette was preserved.
        SKColor scleraSample = cleaned.GetPixel(100, 100);
        Assert.Equal(255, scleraSample.Alpha);
        Assert.Equal(255, scleraSample.Red);
        Assert.Equal(255, scleraSample.Green);
        Assert.Equal(255, scleraSample.Blue);
    }

    [Fact]
    public void Cleanup_crops_tightly_and_downscales_preserving_aspect_ratio()
    {
        using var source = new SKBitmap(400, 400, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using (var canvas = new SKCanvas(source))
        {
            canvas.Clear(SolidWhite);
            using var paint = new SKPaint
            {
                Color = new SKColor(210, 120, 60, 255),
                IsAntialias = false,
                Style = SKPaintStyle.Fill
            };
            canvas.DrawRect(new SKRect(120, 180, 320, 280), paint);
        }

        var service = new ImageCleanupService();
        var options = new ImageCleanupOptions
        {
            CropToContentBounds = true,
            TargetMaxWidth = 100,
            TargetMaxHeight = 100
        };

        using var cleaned = service.Process(source, options);

        Assert.Equal(100, cleaned.Width);
        Assert.Equal(50, cleaned.Height);

        SKColor center = cleaned.GetPixel(50, 25);
        Assert.Equal(255, center.Alpha);
        Assert.InRange(center.Red, 195, 225);
        Assert.InRange(center.Green, 105, 135);
    }

    [Fact]
    public void Cleanup_preserves_creamy_white_calico_fur_adjacent_to_white_background()
    {
        var creamFur = new SKColor(250, 240, 220, 255);
        using var source = new SKBitmap(160, 160, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using (var canvas = new SKCanvas(source))
        {
            canvas.Clear(SolidWhite);
            using var furPaint = new SKPaint
            {
                Color = creamFur,
                IsAntialias = false,
                Style = SKPaintStyle.Fill
            };
            canvas.DrawCircle(80, 80, 45, furPaint);
        }

        var service = new ImageCleanupService();
        using var cleaned = service.Process(source, new ImageCleanupOptions { CropToContentBounds = false });

        Assert.Equal(0, cleaned.GetPixel(0, 0).Alpha);
        Assert.Equal(255, cleaned.GetPixel(80, 80).Alpha);
    }

    private static SKBitmap CreateSyntheticCharacterBitmap(int width, int height)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SolidWhite);

        // Outer light halo ring simulating AI anti-aliased fringe against white background.
        using var haloPaint = new SKPaint
        {
            Color = WhiteHaloFringe,
            IsAntialias = false,
            Style = SKPaintStyle.Fill
        };
        canvas.DrawCircle(100, 100, 52, haloPaint);

        // Solid dark character silhouette.
        using var furPaint = new SKPaint
        {
            Color = DarkFur,
            IsAntialias = false,
            Style = SKPaintStyle.Fill
        };
        canvas.DrawCircle(100, 100, 50, furPaint);

        // Enclosed pure-white eye sclera inside the dark silhouette.
        using var scleraPaint = new SKPaint
        {
            Color = SolidWhite,
            IsAntialias = false,
            Style = SKPaintStyle.Fill
        };
        canvas.DrawCircle(100, 100, 14, scleraPaint);

        return bitmap;
    }
}
