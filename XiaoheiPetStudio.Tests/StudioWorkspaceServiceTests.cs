using System;
using System.IO;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Headless tests for StudioWorkspaceService ingestion, preview cleanup, part override
/// lifecycle, and end-to-end export from disk files.
/// </summary>
public sealed class StudioWorkspaceServiceTests : IDisposable
{
    private readonly string _tempDirectory;

    public StudioWorkspaceServiceTests()
    {
        _tempDirectory = Path.Combine(
            Path.GetTempPath(),
            "XiaoheiPetStudioWorkspaceTests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Workspace_ingests_raw_image_and_part_override_from_disk_and_exports_pack()
    {
        string rawPath = Path.Combine(_tempDirectory, "raw_character.png");
        string earPath = Path.Combine(_tempDirectory, "left_ear.png");
        string outputRoot = Path.Combine(_tempDirectory, "Characters");

        SaveSyntheticPng(rawPath, 240, 240, new SKColor(255, 255, 255, 255), new SKColor(40, 40, 48, 255));
        SaveSyntheticPng(earPath, 80, 80, SKColors.Transparent, new SKColor(200, 90, 50, 255));

        var cleanup = new ImageCleanupService();
        var exporter = new AtomicPackExporter(cleanup);
        using var workspace = new StudioWorkspaceService(cleanup, exporter);

        workspace.LoadRawImage(rawPath);
        Assert.NotNull(workspace.CleanedPreviewBitmap);

        workspace.SetPartOverride(CharacterPartKind.MainEarLeft, earPath, requiresBackgroundRemoval: false);
        Assert.Single(workspace.GetPartOverrides());

        CharacterPackExportResult result = workspace.ExportPack("calico-cat", "Mèo Tam Thể", outputRoot);

        Assert.True(File.Exists(Path.Combine(result.CharacterDirectory, "main_idle.png")));
        Assert.True(File.Exists(Path.Combine(result.CharacterDirectory, "main_ear_l.png")));
        Assert.True(File.Exists(Path.Combine(result.CharacterDirectory, "rig.json")));
        Assert.True(File.Exists(Path.Combine(result.CharacterDirectory, "anim.json")));

        CharacterAnimationConfig anim = CharacterPackJsonSerializer.DeserializeAnimation(
            File.ReadAllText(Path.Combine(result.CharacterDirectory, "anim.json")));
        Assert.Equal("calico-cat", anim.CharacterId);
        Assert.Equal("Mèo Tam Thể", anim.DisplayName);

        Assert.True(workspace.RemovePartOverride(CharacterPartKind.MainEarLeft));
        Assert.Empty(workspace.GetPartOverrides());
    }

    private static void SaveSyntheticPng(string path, int width, int height, SKColor bgColor, SKColor shapeColor)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(bgColor);
            using var paint = new SKPaint
            {
                Color = shapeColor,
                IsAntialias = false,
                Style = SKPaintStyle.Fill
            };
            canvas.DrawCircle(width / 2f, height / 2f, Math.Min(width, height) * 0.3f, paint);
        }

        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream stream = File.Open(path, FileMode.Create, FileAccess.Write);
        data.SaveTo(stream);
    }
}
