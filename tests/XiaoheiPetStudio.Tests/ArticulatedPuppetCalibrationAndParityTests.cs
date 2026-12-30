using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

public sealed class ArticulatedPuppetCalibrationAndParityTests : IDisposable
{
    private readonly string _tempRoot;

    public ArticulatedPuppetCalibrationAndParityTests()
    {
        _tempRoot = Path.Combine(
            Path.GetTempPath(),
            "XiaoheiPuppetParityTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    [Fact]
    public void Exporting_main_head_core_and_mini_rig_base_fills_dark_eye_sockets_with_sclera_by_default()
    {
        using SKBitmap rawMain = CreatePaintedCatBitmap(240, 240);
        using SKBitmap rawMini = CreatePaintedMiniBitmap(160, 160);

        var rig = new CharacterRigConfig
        {
            MainLeftEyeX = 0.38,
            MainLeftEyeY = 0.38,
            MainRightEyeX = 0.62,
            MainRightEyeY = 0.38,
            MainEyeRx = 0.08,
            MainEyeRy = 0.07,
            MiniLeftEyeX = 0.36,
            MiniLeftEyeY = 0.45,
            MiniRightEyeX = 0.64,
            MiniRightEyeY = 0.45,
            MiniEyeRx = 0.09,
            MiniEyeRy = 0.09
        };

        var exporter = new AtomicPackExporter(new ImageCleanupService(), new PartSplitterService());
        CharacterPackExportResult result = exporter.Export(new CharacterPackExportRequest
        {
            CharacterId = "sclera-cat",
            DisplayName = "Sclera Cat",
            OutputRootDirectory = _tempRoot,
            RawSourceImage = rawMain,
            SplitBounds = new PartSplitBounds(),
            RigConfig = rig,
            PartOverrides = new Dictionary<CharacterPartKind, PartImageSource>
            {
                [CharacterPartKind.MiniRigBase] = new PartImageSource(rawMini, requiresBackgroundRemoval: false)
            },
            CleanupOptions = new ImageCleanupOptions
            {
                SkipBackgroundRemoval = true,
                CropToContentBounds = false
            }
        });

        using SKBitmap exportedHeadCore = SKBitmap.Decode(
            File.ReadAllBytes(Path.Combine(result.CharacterDirectory, "main_head_core.png")));
        using SKBitmap exportedMiniBase = SKBitmap.Decode(
            File.ReadAllBytes(Path.Combine(result.CharacterDirectory, "mini_rig_base.png")));

        SKColor mainEyePixel = exportedHeadCore.GetPixel(
            (int)Math.Round(rig.MainLeftEyeX * exportedHeadCore.Width),
            (int)Math.Round(rig.MainLeftEyeY * exportedHeadCore.Height));
        SKColor miniEyePixel = exportedMiniBase.GetPixel(
            (int)Math.Round(rig.MiniLeftEyeX * exportedMiniBase.Width),
            (int)Math.Round(rig.MiniLeftEyeY * exportedMiniBase.Height));

        Assert.True(mainEyePixel.Alpha >= 240);
        Assert.True((mainEyePixel.Red >= 240) && (mainEyePixel.Green >= 240) && (mainEyePixel.Blue >= 240));
        Assert.True(miniEyePixel.Alpha >= 240);
        Assert.True((miniEyePixel.Red >= 240) && (miniEyePixel.Green >= 240) && (miniEyePixel.Blue >= 240));
    }

    [Fact]
    public void Increasing_joint_overlap_ratio_reduces_articulated_seam_gap()
    {
        using SKBitmap character = CreatePaintedCatBitmap(220, 220);
        var rig = new CharacterRigConfig
        {
            NeckPivotX = 0.50,
            NeckPivotY = 0.56,
            TailPivotX = 0.72,
            TailPivotY = 0.80,
            EarLeftPivotX = 0.30,
            EarLeftPivotY = 0.25,
            EarRightPivotX = 0.70,
            EarRightPivotY = 0.25
        };

        var diagnosticsService = new SplitRigDiagnosticsService();

        SplitRigDiagnosticsResult zeroOverlap = diagnosticsService.Analyze(
            character,
            new PartSplitBounds
            {
                EarBottomY = 0.28,
                HeadBottomY = 0.56,
                LeftEarRightX = 0.42,
                RightEarLeftX = 0.58,
                TailSplitX = 0.72,
                JointOverlapRatio = 0.0,
                JointFeatherRatio = 0.01
            },
            rig);

        SplitRigDiagnosticsResult withOverlap = diagnosticsService.Analyze(
            character,
            new PartSplitBounds
            {
                EarBottomY = 0.28,
                HeadBottomY = 0.56,
                LeftEarRightX = 0.42,
                RightEarLeftX = 0.58,
                TailSplitX = 0.72,
                JointOverlapRatio = 0.06,
                JointFeatherRatio = 0.025
            },
            rig);

        Assert.True(zeroOverlap.SeamGap > 0);
        Assert.True(withOverlap.SeamGap < zeroOverlap.SeamGap);
    }

    [Fact]
    public void Silhouette_calibration_estimator_and_grid_renderer_produce_valid_initial_guesses_and_ruler()
    {
        using SKBitmap character = CreatePaintedCatBitmap(200, 200);
        var estimator = new SilhouetteCalibrationEstimator();
        CalibrationEstimateResult estimate = estimator.EstimateFromFrontCharacter(character);

        Assert.InRange(estimate.SplitBounds.EarBottomY, 0.05, estimate.SplitBounds.HeadBottomY - 0.04);
        Assert.InRange(estimate.RigConfig.MainLeftEyeX, 0.10, estimate.RigConfig.MainRightEyeX - 0.04);
        Assert.InRange(estimate.WalkRig.FrontLeftLeg.Y, 0.50, 0.98);

        var gridRenderer = new CalibrationGridRenderer();
        using SKBitmap grid = gridRenderer.Render(character, estimate);
        Assert.True(grid.Width > character.Width);
        Assert.True(grid.Height > character.Height);
    }

    [Fact]
    public void Live_preview_renderer_draws_happy_eye_arcs_and_blush_distinct_from_idle()
    {
        using SKBitmap character = CreatePaintedCatBitmap(200, 200);
        var rig = new CharacterRigConfig
        {
            MainLeftEyeX = 0.38,
            MainLeftEyeY = 0.38,
            MainRightEyeX = 0.62,
            MainRightEyeY = 0.38,
            MainEyeRx = 0.08,
            MainEyeRy = 0.07
        };

        var assets = new LivePreviewAssetSet { IdleFallback = character };
        var renderer = new LivePreviewRenderer();

        using var idleSurface = new SKBitmap(256, 256, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var happySurface = new SKBitmap(256, 256, SKColorType.Bgra8888, SKAlphaType.Premul);

        using (var c1 = new SKCanvas(idleSurface))
        {
            renderer.Render(c1, 256, 256, new LivePreviewFramePose { State = PreviewAnimationState.Idle }, rig, assets);
        }

        using (var c2 = new SKCanvas(happySurface))
        {
            renderer.Render(c2, 256, 256, new LivePreviewFramePose
            {
                State = PreviewAnimationState.Happy,
                BlushIntensity = 0.92f
            }, rig, assets);
        }

        int differingPixels = 0;
        SKColor[] p1 = idleSurface.Pixels;
        SKColor[] p2 = happySurface.Pixels;
        for (int i = 0; i < p1.Length; i++)
        {
            if (p1[i] != p2[i])
            {
                differingPixels++;
            }
        }

        Assert.True(differingPixels > 40);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static SKBitmap CreatePaintedCatBitmap(int width, int height)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);

        using var furPaint = new SKPaint { Color = new SKColor(0xD8, 0xA8, 0x70), IsAntialias = true };
        using var pupilPaint = new SKPaint { Color = new SKColor(0x14, 0x12, 0x16), IsAntialias = true };

        // Ears, head, torso, tail
        canvas.DrawOval(width * 0.30f, height * 0.18f, width * 0.08f, height * 0.14f, furPaint);
        canvas.DrawOval(width * 0.70f, height * 0.18f, width * 0.08f, height * 0.14f, furPaint);
        canvas.DrawOval(width * 0.50f, height * 0.38f, width * 0.24f, height * 0.20f, furPaint);
        canvas.DrawOval(width * 0.50f, height * 0.72f, width * 0.22f, height * 0.20f, furPaint);
        canvas.DrawOval(width * 0.74f, height * 0.76f, width * 0.12f, height * 0.07f, furPaint);

        // Dark painted pupils at eye sockets
        canvas.DrawCircle(width * 0.38f, height * 0.38f, width * 0.045f, pupilPaint);
        canvas.DrawCircle(width * 0.62f, height * 0.38f, width * 0.045f, pupilPaint);

        return bitmap;
    }

    private static SKBitmap CreatePaintedMiniBitmap(int width, int height)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);

        using var furPaint = new SKPaint { Color = new SKColor(0xEE, 0xC4, 0x8A), IsAntialias = true };
        using var pupilPaint = new SKPaint { Color = new SKColor(0x12, 0x10, 0x14), IsAntialias = true };

        canvas.DrawOval(width * 0.50f, height * 0.50f, width * 0.36f, height * 0.34f, furPaint);
        canvas.DrawCircle(width * 0.36f, height * 0.45f, width * 0.06f, pupilPaint);
        canvas.DrawCircle(width * 0.64f, height * 0.45f, width * 0.06f, pupilPaint);

        return bitmap;
    }
}
