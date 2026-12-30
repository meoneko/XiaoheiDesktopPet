using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Headless Seam 1 tests for visual part splitting, rig persistence, and external override precedence.
/// </summary>
public sealed class PartSplitterServiceTests : IDisposable
{
    private static readonly SKColor SolidWhite = new(255, 255, 255, 255);
    private static readonly SKColor LeftEarColor = new(220, 60, 60, 255);
    private static readonly SKColor RightEarColor = new(60, 200, 80, 255);
    private static readonly SKColor HeadCoreColor = new(50, 50, 65, 255);
    private static readonly SKColor BodyColor = new(70, 120, 210, 255);
    private static readonly SKColor TailColor = new(220, 170, 50, 255);
    private static readonly SKColor OverrideMagenta = new(210, 50, 200, 255);

    private readonly string _tempRoot;

    public PartSplitterServiceTests()
    {
        _tempRoot = Path.Combine(
            Path.GetTempPath(),
            "XiaoheiPetStudioSplitterTests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public void Split_slices_cleaned_character_into_six_aligned_articulated_layers()
    {
        using var character = CreateColorCodedCharacter(200, 200, SKColors.Transparent);
        var bounds = new PartSplitBounds
        {
            EarBottomY = 0.30,
            HeadBottomY = 0.55,
            LeftEarRightX = 0.40,
            RightEarLeftX = 0.60,
            TailSplitX = 0.70
        };

        var splitter = new PartSplitterService();
        using SplitPartSet parts = splitter.Split(character, bounds);

        Assert.Equal(200, parts.MainHead.Width);
        Assert.Equal(200, parts.MainHeadCore.Width);
        Assert.Equal(200, parts.MainEarLeft.Width);
        Assert.Equal(200, parts.MainEarRight.Width);
        Assert.Equal(200, parts.MainBody.Width);
        Assert.Equal(200, parts.MainTail.Width);

        // Left ear pixel (30, 30) belongs to MainEarLeft and MainHead only.
        Assert.Equal(255, parts.MainEarLeft.GetPixel(30, 30).Alpha);
        Assert.Equal(255, parts.MainHead.GetPixel(30, 30).Alpha);
        Assert.Equal(0, parts.MainHeadCore.GetPixel(30, 30).Alpha);
        Assert.Equal(0, parts.MainEarRight.GetPixel(30, 30).Alpha);

        // Right ear pixel (170, 30) belongs to MainEarRight and MainHead only.
        Assert.Equal(255, parts.MainEarRight.GetPixel(170, 30).Alpha);
        Assert.Equal(0, parts.MainHeadCore.GetPixel(170, 30).Alpha);

        // Head core pixel (100, 80) belongs to MainHeadCore and MainHead only.
        Assert.Equal(255, parts.MainHeadCore.GetPixel(100, 80).Alpha);
        Assert.Equal(0, parts.MainBody.GetPixel(100, 80).Alpha);

        // Body pixel (80, 150) belongs to MainBody only.
        Assert.Equal(255, parts.MainBody.GetPixel(80, 150).Alpha);
        Assert.Equal(0, parts.MainTail.GetPixel(80, 150).Alpha);

        // Tail pixel (170, 150) belongs to MainTail only.
        Assert.Equal(255, parts.MainTail.GetPixel(170, 150).Alpha);
        Assert.Equal(0, parts.MainBody.GetPixel(170, 150).Alpha);
    }

    [Fact]
    public void Split_adds_overlapping_joint_margins_so_rotations_never_open_hard_seams()
    {
        using var character = CreateSolidTransparentSquare(200, 200, BodyColor);
        var bounds = new PartSplitBounds
        {
            EarBottomY = 0.30,
            HeadBottomY = 0.55,
            LeftEarRightX = 0.40,
            RightEarLeftX = 0.60,
            TailSplitX = 0.70
        };

        var splitter = new PartSplitterService();
        using SplitPartSet parts = splitter.Split(character, bounds);

        // Neck joint (y=106 is 4px above headBottomPx=110): both head core and body overlap.
        Assert.True(parts.MainHeadCore.GetPixel(100, 106).Alpha > 0);
        Assert.True(parts.MainBody.GetPixel(100, 106).Alpha > 0);

        // Tail joint (x=136 is 4px left of tailSplitPx=140): both body and tail overlap.
        Assert.True(parts.MainBody.GetPixel(136, 150).Alpha > 0);
        Assert.True(parts.MainTail.GetPixel(136, 150).Alpha > 0);

        // Left ear joint (y=64 is 4px below earBottomPx=60): both ear and head core overlap.
        Assert.True(parts.MainEarLeft.GetPixel(50, 64).Alpha > 0);
        Assert.True(parts.MainHeadCore.GetPixel(50, 64).Alpha > 0);
    }

    [Fact]
    public void Export_with_split_bounds_writes_split_parts_preserves_rig_and_respects_external_override()
    {
        using var rawCharacter = CreateColorCodedCharacter(200, 200, SolidWhite);
        using var externalLeftEar = CreateSolidTransparentSquare(60, 60, OverrideMagenta);

        var customRig = new CharacterRigConfig
        {
            MainCenterX = 0.51,
            NeckPivotX = 0.49,
            NeckPivotY = 0.56,
            TailPivotX = 0.74,
            TailPivotY = 0.82,
            EarLeftPivotX = 0.22,
            EarLeftPivotY = 0.25,
            EarRightPivotX = 0.66,
            EarRightPivotY = 0.24,
            MainLeftEyeX = 0.28,
            MainLeftEyeY = 0.39,
            MainRightEyeX = 0.62,
            MainRightEyeY = 0.39,
            MainEyeRx = 0.085,
            MainEyeRy = 0.068,
            EyelidColorHex = "#3A2E2A",
            IrisColorHex = "#48A860",
            PupilColorHex = "#101014",
            BlushColorHex = "#FF99AA"
        };

        var request = new CharacterPackExportRequest
        {
            CharacterId = "rigged-cat",
            DisplayName = "Mèo Gắn Xương",
            OutputRootDirectory = _tempRoot,
            RawSourceImage = rawCharacter,
            SplitBounds = new PartSplitBounds
            {
                EarBottomY = 0.30,
                HeadBottomY = 0.55,
                LeftEarRightX = 0.40,
                RightEarLeftX = 0.60,
                TailSplitX = 0.70
            },
            PartOverrides = new Dictionary<CharacterPartKind, PartImageSource>
            {
                [CharacterPartKind.MainEarLeft] = new PartImageSource(externalLeftEar, requiresBackgroundRemoval: false)
            },
            RigConfig = customRig,
            CleanupOptions = new ImageCleanupOptions
            {
                CropToContentBounds = false
            }
        };

        var exporter = new AtomicPackExporter(new ImageCleanupService());
        CharacterPackExportResult result = exporter.Export(request);

        string[] expectedFiles =
        {
            "main_idle.png",
            "main_head.png",
            "main_head_core.png",
            "main_ear_l.png",
            "main_ear_r.png",
            "main_body.png",
            "main_tail.png",
            "rig.json",
            "anim.json"
        };

        foreach (string fileName in expectedFiles)
        {
            Assert.True(File.Exists(Path.Combine(result.CharacterDirectory, fileName)), $"Missing {fileName}");
        }

        // Verify external override won for main_ear_l.png.
        using SKBitmap exportedEarLeft = SKBitmap.Decode(
            File.ReadAllBytes(Path.Combine(result.CharacterDirectory, "main_ear_l.png")));
        SKColor earCenter = exportedEarLeft.GetPixel(exportedEarLeft.Width / 2, exportedEarLeft.Height / 2);
        Assert.Equal(255, earCenter.Alpha);
        Assert.InRange(earCenter.Red, 195, 225);
        Assert.InRange(earCenter.Blue, 185, 215);

        // Verify rig.json persisted all normalized coordinates and palette colors.
        CharacterRigConfig persistedRig = CharacterPackJsonSerializer.DeserializeRig(
            File.ReadAllText(Path.Combine(result.CharacterDirectory, "rig.json")));
        Assert.Equal(0.51, persistedRig.MainCenterX);
        Assert.Equal(0.74, persistedRig.TailPivotX);
        Assert.Equal(0.085, persistedRig.MainEyeRx);
        Assert.Equal("#3A2E2A", persistedRig.EyelidColorHex);
        Assert.Equal("#48A860", persistedRig.IrisColorHex);
        Assert.Equal("#101014", persistedRig.PupilColorHex);
        Assert.Equal("#FF99AA", persistedRig.BlushColorHex);
    }

    private static SKBitmap CreateColorCodedCharacter(int width, int height, SKColor background)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(background);

        DrawBlock(canvas, new SKRect(20, 20, 60, 55), LeftEarColor);
        DrawBlock(canvas, new SKRect(140, 20, 180, 55), RightEarColor);
        DrawBlock(canvas, new SKRect(45, 56, 155, 108), HeadCoreColor);
        DrawBlock(canvas, new SKRect(40, 112, 136, 185), BodyColor);
        DrawBlock(canvas, new SKRect(144, 112, 185, 185), TailColor);
        return bitmap;
    }

    private static SKBitmap CreateSolidTransparentSquare(int width, int height, SKColor fill)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        DrawBlock(canvas, new SKRect(8, 8, width - 8, height - 8), fill);
        return bitmap;
    }

    private static void DrawBlock(SKCanvas canvas, SKRect rect, SKColor color)
    {
        using var paint = new SKPaint
        {
            Color = color,
            IsAntialias = false,
            Style = SKPaintStyle.Fill
        };
        canvas.DrawRect(rect, paint);
    }
}
