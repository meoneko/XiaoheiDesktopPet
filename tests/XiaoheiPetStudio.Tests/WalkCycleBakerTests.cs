using System;
using System.IO;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Headless Seam 1 tests for WalkCycleBakerService covering Mesh/Bone deformation,
/// grid Sheet Import, foot baseline alignment, eyeTrackingInWalk contracts, and pack export.
/// </summary>
public sealed class WalkCycleBakerTests
{
    private static readonly SKColor SolidWhite = new(255, 255, 255, 255);
    private static readonly SKColor DarkFur = new(34, 32, 40, 255);
    private static readonly SKColor PaintedEyeGold = new(235, 195, 55, 255);

    [Fact]
    public void BakeFromMesh_produces_uniform_strip_with_aligned_baselines_and_painted_eyes_when_tracking_disabled()
    {
        using SKBitmap sideView = CreateSyntheticSideViewCat(240, 200, SolidWhite, DarkFur, PaintedEyeGold);
        var baker = new WalkCycleBakerService(new ImageCleanupService());

        var request = new WalkMeshBakeRequest
        {
            SourceImage = sideView,
            BoneRig = new WalkBoneRig(),
            FrameCount = 10,
            Fps = 12,
            FrameWidth = 120,
            FrameHeight = 100,
            RequiresBackgroundRemoval = true,
            EyeTrackingInWalk = false
        };

        using WalkBakeResult result = baker.BakeFromMesh(request);

        Assert.Equal(10 * 120, result.SheetBitmap.Width);
        Assert.Equal(100, result.SheetBitmap.Height);
        Assert.Equal("walk_sheet.png", result.Config.File);
        Assert.Equal(10, result.Config.FrameCount);
        Assert.Equal(12, result.Config.Fps);
        Assert.Equal(120, result.Config.FrameWidth);
        Assert.Equal(100, result.Config.FrameHeight);
        Assert.False(result.Config.EyeTrackingInWalk);
        Assert.Empty(result.Config.FrameEyes);

        // Verify all frames have aligned foot baselines within 2px tolerance and non-empty silhouettes.
        int[] baselines = MeasureFrameFootBaselines(result.SheetBitmap, frameCount: 10, frameWidth: 120);
        int minBaseline = int.MaxValue;
        int maxBaseline = int.MinValue;
        foreach (int baseline in baselines)
        {
            Assert.True(baseline > 50, $"Expected opaque foot baseline near bottom of frame, got y={baseline}.");
            minBaseline = Math.Min(minBaseline, baseline);
            maxBaseline = Math.Max(maxBaseline, baseline);
        }

        Assert.InRange(maxBaseline - minBaseline, 0, 2);

        // Verify painted eye pixels are preserved in frame 0 when eyeTrackingInWalk is false.
        Assert.True(
            HasWarmPaintedEyePixelInFrame(result.SheetBitmap, frameIndex: 0, frameWidth: 120),
            "Expected painted eye color to be preserved when eyeTrackingInWalk is false.");

        // Verify frames actually animate (frame 0 differs from frame 3).
        Assert.True(
            FramesHaveDistinctPixels(result.SheetBitmap, frameA: 0, frameB: 3, frameWidth: 120),
            "Expected mesh deformation to produce distinct gait poses across frames.");
    }

    [Fact]
    public void BakeFromMesh_with_eyeTrackingInWalk_clears_eye_sockets_and_populates_frameEyes()
    {
        using SKBitmap sideView = CreateSyntheticSideViewCat(240, 200, SolidWhite, DarkFur, PaintedEyeGold);
        var baker = new WalkCycleBakerService(new ImageCleanupService());

        var eyeSpec = new WalkEyeSocketSpec
        {
            LeftX = 0.69,
            LeftY = 0.33,
            RightX = 0.80,
            RightY = 0.33,
            Rx = 0.055,
            Ry = 0.062
        };

        var request = new WalkMeshBakeRequest
        {
            SourceImage = sideView,
            BoneRig = new WalkBoneRig(),
            FrameCount = 8,
            Fps = 10,
            FrameWidth = 140,
            FrameHeight = 110,
            RequiresBackgroundRemoval = true,
            EyeTrackingInWalk = true,
            EyeSockets = eyeSpec
        };

        using WalkBakeResult result = baker.BakeFromMesh(request);

        Assert.Equal(8 * 140, result.SheetBitmap.Width);
        Assert.Equal(110, result.SheetBitmap.Height);
        Assert.True(result.Config.EyeTrackingInWalk);
        Assert.Equal(8, result.Config.FrameEyes.Count);

        for (int frame = 0; frame < 8; frame++)
        {
            WalkFrameEyeSocket socket = result.Config.FrameEyes[frame];
            Assert.InRange(socket.LeftX, 0.05, 0.95);
            Assert.InRange(socket.LeftY, 0.05, 0.95);
            Assert.InRange(socket.RightX, 0.05, 0.95);
            Assert.InRange(socket.RightY, 0.05, 0.95);
            Assert.True(socket.Rx > 0.0);
            Assert.True(socket.Ry > 0.0);

            int leftPxX = (frame * 140) + (int)Math.Round(socket.LeftX * 140);
            int leftPxY = (int)Math.Round(socket.LeftY * 110);
            int rightPxX = (frame * 140) + (int)Math.Round(socket.RightX * 140);
            int rightPxY = (int)Math.Round(socket.RightY * 110);

            Assert.Equal(0, result.SheetBitmap.GetPixel(leftPxX, leftPxY).Alpha);
            Assert.Equal(0, result.SheetBitmap.GetPixel(rightPxX, rightPxY).Alpha);
        }
    }

    [Fact]
    public void BakeFromGridSheet_strips_background_aligns_baselines_and_centers_horizontally()
    {
        // Build a 4x2 grid where each cell has the cat offset vertically and horizontally
        // by different amounts on a solid white background.
        using SKBitmap gridSheet = CreateMisalignedGridSheet(
            columns: 4,
            rows: 2,
            cellWidth: 160,
            cellHeight: 140,
            SolidWhite,
            DarkFur,
            PaintedEyeGold);

        var baker = new WalkCycleBakerService(new ImageCleanupService());
        var request = new WalkSheetImportRequest
        {
            GridSheetImage = gridSheet,
            Columns = 4,
            Rows = 2,
            Fps = 12,
            FrameWidth = 128,
            FrameHeight = 112,
            RequiresBackgroundRemoval = true,
            EyeTrackingInWalk = false
        };

        using WalkBakeResult result = baker.BakeFromGridSheet(request);

        Assert.Equal(8 * 128, result.SheetBitmap.Width);
        Assert.Equal(112, result.SheetBitmap.Height);
        Assert.Equal(8, result.Config.FrameCount);
        Assert.Equal(128, result.Config.FrameWidth);
        Assert.Equal(112, result.Config.FrameHeight);
        Assert.False(result.Config.EyeTrackingInWalk);
        Assert.Empty(result.Config.FrameEyes);

        // Verify background was stripped (corners of each cell are transparent).
        for (int frame = 0; frame < 8; frame++)
        {
            int startX = frame * 128;
            Assert.Equal(0, result.SheetBitmap.GetPixel(startX + 1, 1).Alpha);
            Assert.Equal(0, result.SheetBitmap.GetPixel(startX + 126, 1).Alpha);
        }

        // Verify foot baselines are aligned across all 8 cells despite vertical input jitter.
        int[] baselines = MeasureFrameFootBaselines(result.SheetBitmap, frameCount: 8, frameWidth: 128);
        int minBaseline = int.MaxValue;
        int maxBaseline = int.MinValue;
        foreach (int baseline in baselines)
        {
            minBaseline = Math.Min(minBaseline, baseline);
            maxBaseline = Math.Max(maxBaseline, baseline);
        }

        Assert.InRange(maxBaseline - minBaseline, 0, 2);

        // Verify horizontal centers are aligned across all 8 cells despite horizontal input jitter.
        double[] centers = MeasureFrameHorizontalCenters(result.SheetBitmap, frameCount: 8, frameWidth: 128);
        foreach (double center in centers)
        {
            Assert.InRange(center, 60.0, 68.0);
        }
    }

    [Fact]
    public void BakeFromGridSheet_with_eyeTrackingInWalk_clears_sockets_and_emits_frameEyes()
    {
        using SKBitmap gridSheet = CreateMisalignedGridSheet(
            columns: 2,
            rows: 2,
            cellWidth: 160,
            cellHeight: 140,
            SolidWhite,
            DarkFur,
            PaintedEyeGold);

        var baker = new WalkCycleBakerService(new ImageCleanupService());
        var request = new WalkSheetImportRequest
        {
            GridSheetImage = gridSheet,
            Columns = 2,
            Rows = 2,
            Fps = 8,
            FrameWidth = 120,
            FrameHeight = 100,
            RequiresBackgroundRemoval = true,
            EyeTrackingInWalk = true,
            EyeSockets = new WalkEyeSocketSpec
            {
                LeftX = 0.66,
                LeftY = 0.30,
                RightX = 0.80,
                RightY = 0.30,
                Rx = 0.06,
                Ry = 0.06
            }
        };

        using WalkBakeResult result = baker.BakeFromGridSheet(request);

        Assert.Equal(4 * 120, result.SheetBitmap.Width);
        Assert.Equal(100, result.SheetBitmap.Height);
        Assert.True(result.Config.EyeTrackingInWalk);
        Assert.Equal(4, result.Config.FrameEyes.Count);

        for (int frame = 0; frame < 4; frame++)
        {
            WalkFrameEyeSocket socket = result.Config.FrameEyes[frame];
            int leftPxX = (frame * 120) + (int)Math.Round(socket.LeftX * 120);
            int leftPxY = (int)Math.Round(socket.LeftY * 100);
            Assert.Equal(0, result.SheetBitmap.GetPixel(leftPxX, leftPxY).Alpha);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AtomicPackExporter_persists_baked_walk_sheet_and_anim_json_contract(bool eyeTrackingInWalk)
    {
        string tempRoot = Path.Combine(
            Path.GetTempPath(),
            "XiaoheiPetStudioWalkTests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var cleanup = new ImageCleanupService();
            var baker = new WalkCycleBakerService(cleanup);
            var exporter = new AtomicPackExporter(cleanup);
            using var workspace = new StudioWorkspaceService(cleanup, exporter);

            using SKBitmap sideView = CreateSyntheticSideViewCat(240, 200, SolidWhite, DarkFur, PaintedEyeGold);
            WalkBakeResult bakeResult = baker.BakeFromMesh(new WalkMeshBakeRequest
            {
                SourceImage = sideView,
                BoneRig = new WalkBoneRig(),
                FrameCount = 12,
                Fps = 14,
                FrameWidth = 110,
                FrameHeight = 90,
                RequiresBackgroundRemoval = true,
                EyeTrackingInWalk = eyeTrackingInWalk
            });

            string characterPath = Path.Combine(tempRoot, "character.png");
            using (SKData character = sideView.Encode(SKEncodedImageFormat.Png, 100))
            {
                File.WriteAllBytes(characterPath, character.ToArray());
            }

            workspace.LoadRawImage(characterPath);
            workspace.SetBakedWalkSheet(bakeResult);
            CharacterPackExportResult exportResult = workspace.ExportPack(
                "walk-cat",
                "Mèo Đi Bộ",
                tempRoot);

            string walkSheetPath = Path.Combine(exportResult.CharacterDirectory, "walk_sheet.png");
            string animJsonPath = Path.Combine(exportResult.CharacterDirectory, "anim.json");
            Assert.True(File.Exists(walkSheetPath));
            Assert.True(File.Exists(animJsonPath));

            using SKBitmap exportedSheet = SKBitmap.Decode(File.ReadAllBytes(walkSheetPath));
            Assert.NotNull(exportedSheet);
            Assert.Equal(12 * 110, exportedSheet.Width);
            Assert.Equal(90, exportedSheet.Height);

            CharacterAnimationConfig anim = CharacterPackJsonSerializer.DeserializeAnimation(
                File.ReadAllText(animJsonPath));
            WalkSheetConfig walkSheet = Assert.IsType<WalkSheetConfig>(anim.WalkSheet);
            Assert.Equal("walk_sheet.png", walkSheet.File);
            Assert.Equal(12, walkSheet.FrameCount);
            Assert.Equal(14, walkSheet.Fps);
            Assert.Equal(110, walkSheet.FrameWidth);
            Assert.Equal(90, walkSheet.FrameHeight);
            Assert.Equal(eyeTrackingInWalk, walkSheet.EyeTrackingInWalk);

            if (eyeTrackingInWalk)
            {
                Assert.Equal(12, walkSheet.FrameEyes.Count);
            }
            else
            {
                Assert.Empty(walkSheet.FrameEyes);
            }
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    private static SKBitmap CreateSyntheticSideViewCat(
        int width,
        int height,
        SKColor background,
        SKColor furColor,
        SKColor eyeColor)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(background);

        using var furPaint = new SKPaint
        {
            Color = furColor,
            IsAntialias = false,
            Style = SKPaintStyle.Fill
        };

        // Torso
        canvas.DrawOval(new SKRect(width * 0.26f, height * 0.42f, width * 0.72f, height * 0.74f), furPaint);
        // Head
        canvas.DrawOval(new SKRect(width * 0.58f, height * 0.16f, width * 0.88f, height * 0.52f), furPaint);
        // Tail
        canvas.DrawRect(new SKRect(width * 0.10f, height * 0.42f, width * 0.28f, height * 0.54f), furPaint);
        // Four legs reaching down to y = 0.90
        canvas.DrawRect(new SKRect(width * 0.30f, height * 0.66f, width * 0.38f, height * 0.90f), furPaint);
        canvas.DrawRect(new SKRect(width * 0.40f, height * 0.66f, width * 0.48f, height * 0.90f), furPaint);
        canvas.DrawRect(new SKRect(width * 0.56f, height * 0.66f, width * 0.64f, height * 0.90f), furPaint);
        canvas.DrawRect(new SKRect(width * 0.64f, height * 0.66f, width * 0.72f, height * 0.90f), furPaint);

        // Two painted eyes on the head
        using var eyePaint = new SKPaint
        {
            Color = eyeColor,
            IsAntialias = false,
            Style = SKPaintStyle.Fill
        };
        canvas.DrawOval(new SKRect(width * 0.65f, height * 0.28f, width * 0.73f, height * 0.38f), eyePaint);
        canvas.DrawOval(new SKRect(width * 0.76f, height * 0.28f, width * 0.84f, height * 0.38f), eyePaint);

        return bitmap;
    }

    private static int[] MeasureFrameFootBaselines(SKBitmap strip, int frameCount, int frameWidth)
    {
        var baselines = new int[frameCount];
        for (int frame = 0; frame < frameCount; frame++)
        {
            int startX = frame * frameWidth;
            int maxY = -1;
            for (int y = 0; y < strip.Height; y++)
            {
                for (int x = startX; x < startX + frameWidth; x++)
                {
                    if (strip.GetPixel(x, y).Alpha > 40)
                    {
                        maxY = y;
                    }
                }
            }

            baselines[frame] = maxY;
        }

        return baselines;
    }

    private static bool HasWarmPaintedEyePixelInFrame(SKBitmap strip, int frameIndex, int frameWidth)
    {
        int startX = frameIndex * frameWidth;
        for (int y = 0; y < strip.Height; y++)
        {
            for (int x = startX; x < startX + frameWidth; x++)
            {
                SKColor pixel = strip.GetPixel(x, y);
                if ((pixel.Alpha > 200) && (pixel.Red > 180) && (pixel.Green > 140) && (pixel.Blue < 110))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool FramesHaveDistinctPixels(SKBitmap strip, int frameA, int frameB, int frameWidth)
    {
        int startA = frameA * frameWidth;
        int startB = frameB * frameWidth;
        int diffCount = 0;

        for (int y = 0; y < strip.Height; y++)
        {
            for (int x = 0; x < frameWidth; x++)
            {
                SKColor a = strip.GetPixel(startA + x, y);
                SKColor b = strip.GetPixel(startB + x, y);
                if (Math.Abs(a.Alpha - b.Alpha) > 40)
                {
                    diffCount++;
                }
            }
        }

        return diffCount > 25;
    }

    private static SKBitmap CreateMisalignedGridSheet(
        int columns,
        int rows,
        int cellWidth,
        int cellHeight,
        SKColor background,
        SKColor furColor,
        SKColor eyeColor)
    {
        int totalWidth = columns * cellWidth;
        int totalHeight = rows * cellHeight;
        var sheet = new SKBitmap(totalWidth, totalHeight, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var canvas = new SKCanvas(sheet);
        canvas.Clear(background);

        using SKBitmap baseCat = CreateSyntheticSideViewCat(100, 84, SKColors.Transparent, furColor, eyeColor);
        using var paint = new SKPaint
        {
            FilterQuality = SKFilterQuality.High,
            IsAntialias = false
        };

        int index = 0;
        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < columns; col++)
            {
                // Deliberately jitter X and Y per cell to test alignment.
                int jitterX = 8 + ((index * 11) % 36);
                int jitterY = 6 + ((index * 13) % 34);
                float destX = (col * cellWidth) + jitterX;
                float destY = (row * cellHeight) + jitterY;
                canvas.DrawBitmap(baseCat, destX, destY, paint);
                index++;
            }
        }

        return sheet;
    }

    private static double[] MeasureFrameHorizontalCenters(SKBitmap strip, int frameCount, int frameWidth)
    {
        var centers = new double[frameCount];
        for (int frame = 0; frame < frameCount; frame++)
        {
            int startX = frame * frameWidth;
            int minX = frameWidth;
            int maxX = -1;

            for (int y = 0; y < strip.Height; y++)
            {
                for (int x = 0; x < frameWidth; x++)
                {
                    if (strip.GetPixel(startX + x, y).Alpha > 40)
                    {
                        minX = Math.Min(minX, x);
                        maxX = Math.Max(maxX, x);
                    }
                }
            }

            centers[frame] = (minX + maxX) / 2.0;
        }

        return centers;
    }
}
