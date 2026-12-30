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
/// Headless Seam 1 tests for atomic character pack export, part overrides,
/// transparent PNG output verification, and rig.json / anim.json deserialization.
/// </summary>
public sealed class AtomicPackExporterTests : IDisposable
{
    private static readonly SKColor SolidWhite = new(255, 255, 255, 255);
    private static readonly SKColor DarkBody = new(32, 30, 38, 255);
    private static readonly SKColor OverrideGreen = new(46, 180, 96, 255);
    private static readonly SKColor PartBlue = new(60, 120, 210, 255);

    private readonly string _tempRootDirectory;

    public AtomicPackExporterTests()
    {
        _tempRootDirectory = Path.Combine(
            Path.GetTempPath(),
            "XiaoheiPetStudioTests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRootDirectory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRootDirectory))
        {
            Directory.Delete(_tempRootDirectory, recursive: true);
        }
    }

    [Fact]
    public void Export_raw_white_background_image_writes_transparent_png_and_valid_json_contracts()
    {
        using var rawBitmap = CreateWhiteBgCharacterBitmap(300, 300, 120, 160, DarkBody);
        var customRig = new CharacterRigConfig
        {
            MainCenterX = 0.48,
            NeckPivotY = 0.52,
            EyelidColorHex = "#332211",
            BlushColorHex = "#FFAABB"
        };

        var request = new CharacterPackExportRequest
        {
            CharacterId = "test-cat",
            DisplayName = "Mèo Thử Nghiệm",
            BadgeColorHex = "#E68A3E",
            OutputRootDirectory = _tempRootDirectory,
            RawSourceImage = rawBitmap,
            RigConfig = customRig,
            CleanupOptions = new ImageCleanupOptions
            {
                TargetMaxWidth = 128,
                TargetMaxHeight = 128
            }
        };

        var exporter = new AtomicPackExporter(new ImageCleanupService());
        CharacterPackExportResult result = exporter.Export(request);

        string expectedDir = Path.Combine(_tempRootDirectory, "test-cat");
        Assert.Equal(expectedDir, result.CharacterDirectory);
        Assert.True(Directory.Exists(expectedDir));

        // Verify no temporary staging directories remain.
        string[] directories = Directory.GetDirectories(_tempRootDirectory);
        Assert.Single(directories);

        string idlePath = Path.Combine(expectedDir, "main_idle.png");
        string rigPath = Path.Combine(expectedDir, "rig.json");
        string animPath = Path.Combine(expectedDir, "anim.json");

        Assert.True(File.Exists(idlePath));
        Assert.True(File.Exists(rigPath));
        Assert.True(File.Exists(animPath));

        using SKBitmap exportedIdle = SKBitmap.Decode(File.ReadAllBytes(idlePath));
        Assert.NotNull(exportedIdle);
        Assert.Equal(96, exportedIdle.Width);
        Assert.Equal(128, exportedIdle.Height);
        AssertZeroOpaqueWhiteBorderPixels(exportedIdle);

        CharacterRigConfig parsedRig = CharacterPackJsonSerializer.DeserializeRig(File.ReadAllText(rigPath));
        Assert.Equal(0.48, parsedRig.MainCenterX);
        Assert.Equal(0.52, parsedRig.NeckPivotY);
        Assert.Equal("#332211", parsedRig.EyelidColorHex);
        Assert.Equal("#FFAABB", parsedRig.BlushColorHex);

        CharacterAnimationConfig parsedAnim = CharacterPackJsonSerializer.DeserializeAnimation(File.ReadAllText(animPath));
        Assert.Equal("test-cat", parsedAnim.CharacterId);
        Assert.Equal("Mèo Thử Nghiệm", parsedAnim.DisplayName);
        Assert.Equal("#E68A3E", parsedAnim.BadgeColorHex);
    }

    [Fact]
    public void Export_with_individual_part_overrides_writes_each_part_and_prefers_idle_override()
    {
        using var rawBitmap = CreateWhiteBgCharacterBitmap(200, 200, 100, 100, DarkBody);
        using var idleOverride = CreateTransparentPartBitmap(120, 120, OverrideGreen);
        using var headCore = CreateTransparentPartBitmap(100, 90, PartBlue);
        using var earLeft = CreateTransparentPartBitmap(40, 50, PartBlue);
        using var earRight = CreateTransparentPartBitmap(40, 50, PartBlue);
        using var body = CreateTransparentPartBitmap(110, 80, PartBlue);
        using var tail = CreateTransparentPartBitmap(60, 70, PartBlue);

        var overrides = new Dictionary<CharacterPartKind, PartImageSource>
        {
            [CharacterPartKind.MainIdle] = new PartImageSource(idleOverride, requiresBackgroundRemoval: false),
            [CharacterPartKind.MainHeadCore] = new PartImageSource(headCore, requiresBackgroundRemoval: false),
            [CharacterPartKind.MainEarLeft] = new PartImageSource(earLeft, requiresBackgroundRemoval: false),
            [CharacterPartKind.MainEarRight] = new PartImageSource(earRight, requiresBackgroundRemoval: false),
            [CharacterPartKind.MainBody] = new PartImageSource(body, requiresBackgroundRemoval: false),
            [CharacterPartKind.MainTail] = new PartImageSource(tail, requiresBackgroundRemoval: false)
        };

        var request = new CharacterPackExportRequest
        {
            CharacterId = "override-cat",
            DisplayName = "Mèo Tách Lớp",
            OutputRootDirectory = _tempRootDirectory,
            RawSourceImage = rawBitmap,
            PartOverrides = overrides
        };

        var exporter = new AtomicPackExporter(new ImageCleanupService());
        CharacterPackExportResult result = exporter.Export(request);

        string[] expectedPngs =
        {
            "main_idle.png",
            "main_head_core.png",
            "main_ear_l.png",
            "main_ear_r.png",
            "main_body.png",
            "main_tail.png"
        };

        foreach (string fileName in expectedPngs)
        {
            string fullPath = Path.Combine(result.CharacterDirectory, fileName);
            Assert.True(File.Exists(fullPath), $"Expected exported part file {fileName}");
        }

        // Verify main_idle.png came from the green override rather than the dark raw image.
        using SKBitmap exportedIdle = SKBitmap.Decode(
            File.ReadAllBytes(Path.Combine(result.CharacterDirectory, "main_idle.png")));
        SKColor center = exportedIdle.GetPixel(exportedIdle.Width / 2, exportedIdle.Height / 2);
        Assert.Equal(255, center.Alpha);
        Assert.InRange(center.Green, 165, 195);
        Assert.InRange(center.Red, 35, 60);
    }

    [Fact]
    public void Export_overwriting_existing_pack_replaces_files_atomically_without_staging_leftovers()
    {
        using var firstBitmap = CreateWhiteBgCharacterBitmap(160, 160, 80, 80, DarkBody);
        using var secondBitmap = CreateWhiteBgCharacterBitmap(160, 160, 80, 80, PartBlue);
        var exporter = new AtomicPackExporter(new ImageCleanupService());

        exporter.Export(new CharacterPackExportRequest
        {
            CharacterId = "reexport-cat",
            DisplayName = "Phiên Bản 1",
            OutputRootDirectory = _tempRootDirectory,
            RawSourceImage = firstBitmap
        });

        CharacterPackExportResult secondResult = exporter.Export(new CharacterPackExportRequest
        {
            CharacterId = "reexport-cat",
            DisplayName = "Phiên Bản 2",
            OutputRootDirectory = _tempRootDirectory,
            RawSourceImage = secondBitmap
        });

        Assert.Single(Directory.GetDirectories(_tempRootDirectory));

        string animJson = File.ReadAllText(Path.Combine(secondResult.CharacterDirectory, "anim.json"));
        CharacterAnimationConfig anim = CharacterPackJsonSerializer.DeserializeAnimation(animJson);
        Assert.Equal("Phiên Bản 2", anim.DisplayName);
    }

    private static SKBitmap CreateWhiteBgCharacterBitmap(
        int width,
        int height,
        int rectWidth,
        int rectHeight,
        SKColor fillColor)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SolidWhite);

        float left = (width - rectWidth) / 2f;
        float top = (height - rectHeight) / 2f;
        using var paint = new SKPaint
        {
            Color = fillColor,
            IsAntialias = false,
            Style = SKPaintStyle.Fill
        };
        canvas.DrawOval(new SKRect(left, top, left + rectWidth, top + rectHeight), paint);
        return bitmap;
    }

    private static SKBitmap CreateTransparentPartBitmap(int width, int height, SKColor fillColor)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);

        using var paint = new SKPaint
        {
            Color = fillColor,
            IsAntialias = false,
            Style = SKPaintStyle.Fill
        };
        canvas.DrawRect(new SKRect(10, 10, width - 10, height - 10), paint);
        return bitmap;
    }

    private static void AssertZeroOpaqueWhiteBorderPixels(SKBitmap bitmap)
    {
        for (int x = 0; x < bitmap.Width; x++)
        {
            AssertNotOpaqueWhite(bitmap.GetPixel(x, 0));
            AssertNotOpaqueWhite(bitmap.GetPixel(x, bitmap.Height - 1));
        }

        for (int y = 0; y < bitmap.Height; y++)
        {
            AssertNotOpaqueWhite(bitmap.GetPixel(0, y));
            AssertNotOpaqueWhite(bitmap.GetPixel(bitmap.Width - 1, y));
        }
    }

    private static void AssertNotOpaqueWhite(SKColor pixel)
    {
        bool isOpaqueWhite = (pixel.Alpha > 200) && (pixel.Red > 240) && (pixel.Green > 240) && (pixel.Blue > 240);
        Assert.False(isOpaqueWhite, $"Found unexpected opaque white border pixel: {pixel}");
    }
}
