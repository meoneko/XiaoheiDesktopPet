using System;
using System.IO;
using System.Text.Json;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Verifies pure-C# animated GIF encoding, Dark+Light Contact Sheet generation,
/// and structured metrics JSON across all PreviewAnimationState values.
/// </summary>
public sealed class PreviewArtifactServiceTests : IDisposable
{
    private readonly string _tempDir;

    public PreviewArtifactServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "xiaohei-preview-artifact-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Theory]
    [InlineData(PreviewAnimationState.Idle)]
    [InlineData(PreviewAnimationState.Walk)]
    [InlineData(PreviewAnimationState.Happy)]
    [InlineData(PreviewAnimationState.Sleep)]
    [InlineData(PreviewAnimationState.Fly)]
    [InlineData(PreviewAnimationState.MiniCompanion)]
    public void Generates_contact_sheet_looping_gif_and_metrics_for_every_animation_state(PreviewAnimationState state)
    {
        string rawPath = Path.Combine(_tempDir, $"raw_{state}.png");
        WriteTestCharacterPng(rawPath, 160, 160);

        var cleanup = new ImageCleanupService();
        var exporter = new AtomicPackExporter(cleanup);
        using var workspace = new StudioWorkspaceService(cleanup, exporter);
        workspace.LoadRawImage(rawPath);

        if (state == PreviewAnimationState.Walk)
        {
            var baker = new WalkCycleBakerService(cleanup);
            using var walkSource = CreateSolidBitmap(96, 96, new SKColor(30, 30, 36, 255));
            workspace.SetBakedWalkSheet(baker.BakeFromMesh(new WalkMeshBakeRequest
            {
                SourceImage = walkSource,
                FrameCount = 8,
                Fps = 8,
                FrameWidth = 96,
                FrameHeight = 96,
                RequiresBackgroundRemoval = false
            }));
        }

        string projectDir = Path.Combine(_tempDir, $"proj_{state}");
        var projectService = new StudioProjectService();
        projectService.SaveProject(projectDir, workspace, "calico", "Calico");

        var artifactService = new PreviewArtifactService(projectService: projectService);
        RunArtifactResult result = artifactService.GenerateRunArtifact(
            workspace,
            new RunArtifactRequest
            {
                State = state,
                FrameCount = 4,
                Fps = 8,
                FrameWidth = 128,
                FrameHeight = 128
            },
            projectDir);

        Assert.True(File.Exists(result.ContactSheetPath));
        Assert.True(File.Exists(result.AnimatedPreviewPath));
        Assert.True(File.Exists(result.MetricsPath));

        // Skia path overloads open inheritable native handles; a Host child process started by a parallel test
        // would keep the file locked and break temp cleanup.
        using (SKBitmap contactSheet = SKBitmap.Decode(File.ReadAllBytes(result.ContactSheetPath)))
        {
            Assert.NotNull(contactSheet);
            Assert.True(contactSheet.Width > 128 * 4);
            Assert.True(contactSheet.Height > 128 * 2);
        }

        byte[] gifBytes = File.ReadAllBytes(result.AnimatedPreviewPath);
        Assert.True(gifBytes.Length > 32);
        Assert.Equal((byte)'G', gifBytes[0]);
        Assert.Equal((byte)'I', gifBytes[1]);
        Assert.Equal((byte)'F', gifBytes[2]);
        Assert.Equal((byte)'8', gifBytes[3]);
        Assert.Equal((byte)'9', gifBytes[4]);
        Assert.Equal((byte)'a', gifBytes[5]);
        Assert.Equal(0x3B, gifBytes[^1]);

        using (SKCodec codec = SKCodec.Create(new MemoryStream(gifBytes)))
        {
            Assert.NotNull(codec);
            Assert.Equal(4, codec.FrameCount);
        }

        using JsonDocument metricsDoc = JsonDocument.Parse(File.ReadAllText(result.MetricsPath));
        Assert.Equal(4, metricsDoc.RootElement.GetProperty("frameCount").GetInt32());
        Assert.Equal(4, metricsDoc.RootElement.GetProperty("nonEmptyFrameCount").GetInt32());
    }

    private static void WriteTestCharacterPng(string path, int width, int height)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(new SKColor(255, 255, 255, 255));

        using var bodyPaint = new SKPaint { Color = new SKColor(34, 34, 42, 255), IsAntialias = true };
        canvas.DrawCircle(width * 0.5f, height * 0.5f, width * 0.30f, bodyPaint);

        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream stream = File.Create(path);
        data.SaveTo(stream);
    }

    private static SKBitmap CreateSolidBitmap(int width, int height, SKColor color)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var paint = new SKPaint { Color = color, IsAntialias = true };
        canvas.DrawCircle(width * 0.5f, height * 0.5f, width * 0.3f, paint);
        return bitmap;
    }
}
