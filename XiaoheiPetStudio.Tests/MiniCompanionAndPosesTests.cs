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
/// Headless tests for main special-state poses, mini companion assets, and mini eye-socket rigging.
/// </summary>
public sealed class MiniCompanionAndPosesTests : IDisposable
{
    private static readonly SKColor SolidWhite = new(255, 255, 255, 255);
    private static readonly SKColor PoseColor = new(90, 60, 140, 255);

    private readonly string _tempRoot;

    public MiniCompanionAndPosesTests()
    {
        _tempRoot = Path.Combine(
            Path.GetTempPath(),
            "XiaoheiPetStudioMiniTests",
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
    public void Export_writes_defringed_main_special_poses_and_mini_sprites_with_mini_eye_coordinates()
    {
        using var raw = CreateWhiteBgBitmap(160, 160);
        using var sleep = CreateWhiteBgBitmap(120, 90);
        using var fly = CreateWhiteBgBitmap(120, 90);
        using var miniBase = CreateWhiteBgBitmap(100, 100);
        using var miniSleep = CreateWhiteBgBitmap(100, 80);
        using var miniFly = CreateWhiteBgBitmap(100, 80);

        var rig = new CharacterRigConfig
        {
            MiniCenterX = 0.48,
            MiniLeftEyeX = 0.33,
            MiniLeftEyeY = 0.44,
            MiniRightEyeX = 0.70,
            MiniRightEyeY = 0.45,
            MiniEyeRx = 0.11,
            MiniEyeRy = 0.12
        };

        var request = new CharacterPackExportRequest
        {
            CharacterId = "mini-pack",
            DisplayName = "Gói Bé Phụ",
            OutputRootDirectory = _tempRoot,
            RawSourceImage = raw,
            RigConfig = rig,
            PartOverrides = new Dictionary<CharacterPartKind, PartImageSource>
            {
                [CharacterPartKind.MainSleep] = new PartImageSource(sleep, requiresBackgroundRemoval: true),
                [CharacterPartKind.MainFly] = new PartImageSource(fly, requiresBackgroundRemoval: true),
                [CharacterPartKind.MiniRigBase] = new PartImageSource(miniBase, requiresBackgroundRemoval: true),
                [CharacterPartKind.MiniSleep] = new PartImageSource(miniSleep, requiresBackgroundRemoval: true),
                [CharacterPartKind.MiniFly] = new PartImageSource(miniFly, requiresBackgroundRemoval: true)
            }
        };

        CharacterPackExportResult result = new AtomicPackExporter(new ImageCleanupService()).Export(request);

        string[] posePngs = { "main_sleep.png", "main_fly.png", "mini_rig_base.png", "mini_sleep.png", "mini_fly.png" };
        foreach (string fileName in posePngs)
        {
            string path = Path.Combine(result.CharacterDirectory, fileName);
            Assert.True(File.Exists(path), $"Missing {fileName}");

            using SKBitmap decoded = SKBitmap.Decode(File.ReadAllBytes(path));
            Assert.Equal(0, decoded.GetPixel(0, 0).Alpha);
            Assert.Equal(255, decoded.GetPixel(decoded.Width / 2, decoded.Height / 2).Alpha);
        }

        CharacterRigConfig persisted = CharacterPackJsonSerializer.DeserializeRig(
            File.ReadAllText(Path.Combine(result.CharacterDirectory, "rig.json")));
        Assert.Equal(0.48, persisted.MiniCenterX);
        Assert.Equal(0.33, persisted.MiniLeftEyeX);
        Assert.Equal(0.45, persisted.MiniRightEyeY);
        Assert.Equal(0.11, persisted.MiniEyeRx);
        Assert.Equal(0.12, persisted.MiniEyeRy);
    }

    [Fact]
    public void Dragging_mini_handles_updates_normalized_mini_rig_coordinates()
    {
        var controller = new MiniCompanionController(new CharacterRigConfig());
        var imageRect = new SKRect(50f, 50f, 250f, 250f);

        controller.DragHandle(MiniHandleKind.LeftEyeCenter, 110f, 150f, imageRect);
        controller.DragHandle(MiniHandleKind.RightEyeCenter, 190f, 160f, imageRect);
        controller.DragHandle(MiniHandleKind.LeftEyeRadius, 130f, 175f, imageRect);
        controller.DragHandle(MiniHandleKind.CenterX, 140f, 240f, imageRect);

        Assert.Equal(0.30, controller.RigConfig.MiniLeftEyeX, precision: 3);
        Assert.Equal(0.50, controller.RigConfig.MiniLeftEyeY, precision: 3);
        Assert.Equal(0.70, controller.RigConfig.MiniRightEyeX, precision: 3);
        Assert.Equal(0.55, controller.RigConfig.MiniRightEyeY, precision: 3);
        Assert.Equal(0.10, controller.RigConfig.MiniEyeRx, precision: 3);
        Assert.Equal(0.125, controller.RigConfig.MiniEyeRy, precision: 3);
        Assert.Equal(0.45, controller.RigConfig.MiniCenterX, precision: 3);

        // Main-character coordinates must be preserved untouched.
        Assert.Equal(new CharacterRigConfig().MainLeftEyeX, controller.RigConfig.MainLeftEyeX);

        MiniHandleKind hit = controller.HitTestHandle(110f, 150f, imageRect);
        Assert.Equal(MiniHandleKind.LeftEyeCenter, hit);
    }

    [Fact]
    public void Workspace_previews_cleaned_part_override_for_mini_base_sprite()
    {
        string miniPath = Path.Combine(_tempRoot, "mini.png");
        using (SKBitmap source = CreateWhiteBgBitmap(100, 100))
        using (SKImage image = SKImage.FromBitmap(source))
        using (SKData data = image.Encode(SKEncodedImageFormat.Png, 100))
        using (FileStream stream = File.Open(miniPath, FileMode.Create, FileAccess.Write))
        {
            data.SaveTo(stream);
        }

        var cleanup = new ImageCleanupService();
        using var workspace = new StudioWorkspaceService(cleanup, new AtomicPackExporter(cleanup));
        workspace.SetPartOverride(CharacterPartKind.MiniRigBase, miniPath, requiresBackgroundRemoval: true);

        using SKBitmap? preview = workspace.CreatePartPreview(CharacterPartKind.MiniRigBase);
        Assert.NotNull(preview);
        Assert.Equal(0, preview!.GetPixel(0, 0).Alpha);
        Assert.Equal(255, preview.GetPixel(preview.Width / 2, preview.Height / 2).Alpha);

        Assert.Null(workspace.CreatePartPreview(CharacterPartKind.MiniSleep));
    }

    private static SKBitmap CreateWhiteBgBitmap(int width, int height)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SolidWhite);
        using var paint = new SKPaint
        {
            Color = PoseColor,
            IsAntialias = false,
            Style = SKPaintStyle.Fill
        };
        canvas.DrawOval(new SKRect(width * 0.2f, height * 0.2f, width * 0.8f, height * 0.8f), paint);
        return bitmap;
    }
}
