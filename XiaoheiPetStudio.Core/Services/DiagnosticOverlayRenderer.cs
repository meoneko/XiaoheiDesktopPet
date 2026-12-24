using System;
using System.Collections.Generic;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Renders a rig and split Diagnostic Overlay PNG depicting split boundaries, overlap margins,
/// articulated pivots, eye sockets, and any detected seam-gap zones.
/// </summary>
public sealed class DiagnosticOverlayRenderer
{
    private static readonly SKColor BackdropColor = new(0x16, 0x18, 0x20);
    private static readonly SKColor SplitLineColor = new(0x52, 0xD1, 0xFF, 0xE0);
    private static readonly SKColor OverlapBandColor = new(0x52, 0xD1, 0xFF, 0x35);
    private static readonly SKColor PivotColor = new(0xFF, 0xC8, 0x57);
    private static readonly SKColor EyeSocketColor = new(0x63, 0xE6, 0xBE);
    private static readonly SKColor SeamGapColor = new(0xFF, 0x4D, 0x6D, 0xE0);
    private static readonly SKColor AnchorPointColor = new(0xFF, 0x59, 0x64);
    private static readonly SKColor StanceTrajectoryColor = new(0x4E, 0xC9, 0xB0, 0xE6);
    private static readonly SKColor SwingTrajectoryColor = new(0xFF, 0xC8, 0x57, 0xE6);
    private static readonly SKColor PinFillColor = new(0x52, 0xD1, 0xFF);
    private static readonly SKColor ProblemZoneFillColor = new(0xFF, 0x4D, 0x6D, 0x45);
    private const float GridStrokeWidth = 1.5f;
    private const float ProblemLabelTextSize = 11f;

    public SKBitmap Render(
        SKBitmap cleanedCharacter,
        PartSplitBounds splitBounds,
        CharacterRigConfig rigConfig,
        SplitRigDiagnosticsResult? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(cleanedCharacter);
        ArgumentNullException.ThrowIfNull(splitBounds);
        ArgumentNullException.ThrowIfNull(rigConfig);

        int w = Math.Max(1, cleanedCharacter.Width);
        int h = Math.Max(1, cleanedCharacter.Height);

        var output = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        try
        {
            using var canvas = new SKCanvas(output);
            canvas.Clear(BackdropColor);
            canvas.DrawBitmap(cleanedCharacter, 0f, 0f);

            PartSplitBounds bounds = splitBounds.Normalized();
            float earY = (float)(bounds.EarBottomY * h);
            float headY = (float)(bounds.HeadBottomY * h);
            float leftEarX = (float)(bounds.LeftEarRightX * w);
            float rightEarX = (float)(bounds.RightEarLeftX * w);
            float tailX = (float)(bounds.TailSplitX * w);
            float overlapY = (float)(bounds.JointOverlapRatio * h);
            float overlapX = (float)(bounds.JointOverlapRatio * w);

            using (var bandPaint = new SKPaint { Color = OverlapBandColor, Style = SKPaintStyle.Fill })
            {
                canvas.DrawRect(0f, headY - overlapY, w, overlapY * 2f, bandPaint);
                canvas.DrawRect(0f, earY - overlapY, w, overlapY * 2f, bandPaint);
                canvas.DrawRect(tailX - overlapX, headY, overlapX * 2f, h - headY, bandPaint);
            }

            using (var dash = SKPathEffect.CreateDash(new[] { 5f, 3f }, 0f))
            using (var linePaint = new SKPaint
            {
                Color = SplitLineColor,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1.5f,
                PathEffect = dash,
                IsAntialias = true
            })
            {
                canvas.DrawLine(0f, earY, w, earY, linePaint);
                canvas.DrawLine(0f, headY, w, headY, linePaint);
                canvas.DrawLine(leftEarX, 0f, leftEarX, earY, linePaint);
                canvas.DrawLine(rightEarX, 0f, rightEarX, earY, linePaint);
                canvas.DrawLine(tailX, headY, tailX, h, linePaint);
            }

            DrawPivot(canvas, (float)(rigConfig.NeckPivotX * w), (float)(rigConfig.NeckPivotY * h));
            DrawPivot(canvas, (float)(rigConfig.TailPivotX * w), (float)(rigConfig.TailPivotY * h));
            DrawPivot(canvas, (float)(rigConfig.EarLeftPivotX * w), (float)(rigConfig.EarLeftPivotY * h));
            DrawPivot(canvas, (float)(rigConfig.EarRightPivotX * w), (float)(rigConfig.EarRightPivotY * h));

            using (var eyePaint = new SKPaint
            {
                Color = EyeSocketColor,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1.6f,
                IsAntialias = true
            })
            {
                float rx = (float)(rigConfig.MainEyeRx * w);
                float ry = (float)(rigConfig.MainEyeRy * h);
                canvas.DrawOval((float)(rigConfig.MainLeftEyeX * w), (float)(rigConfig.MainLeftEyeY * h), rx, ry, eyePaint);
                canvas.DrawOval((float)(rigConfig.MainRightEyeX * w), (float)(rigConfig.MainRightEyeY * h), rx, ry, eyePaint);
            }

            if ((diagnostics is not null) && (diagnostics.SeamGapPoints.Count > 0))
            {
                using var gapPaint = new SKPaint
                {
                    Color = SeamGapColor,
                    Style = SKPaintStyle.Fill,
                    IsAntialias = false
                };

                foreach (SKPoint pt in diagnostics.SeamGapPoints)
                {
                    canvas.DrawRect(pt.X - 1f, pt.Y - 1f, 2f, 2f, gapPaint);
                }
            }

            return output;
        }
        catch
        {
            output.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Renders a Walk Cycle Diagnostic Overlay PNG visualizing the 6 bone pins, fixed anatomical
    /// Anchor Point, and sampled paw trajectories (stance vs. swing) over the side-view source.
    /// </summary>
    public SKBitmap RenderWalkOverlay(
        SKBitmap walkSource,
        WalkBoneRig boneRig,
        GaitProfile gaitProfile,
        WalkMeshDeformer? deformer = null,
        int trajectorySamples = 48)
    {
        ArgumentNullException.ThrowIfNull(walkSource);
        ArgumentNullException.ThrowIfNull(boneRig);
        ArgumentNullException.ThrowIfNull(gaitProfile);

        WalkMeshDeformer meshDeformer = deformer ?? new WalkMeshDeformer();
        GaitProfile profile = gaitProfile.Normalized();
        int samples = Math.Clamp(trajectorySamples, 16, 120);

        int w = Math.Max(1, walkSource.Width);
        int h = Math.Max(1, walkSource.Height);

        var output = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        try
        {
            using var canvas = new SKCanvas(output);
            canvas.Clear(BackdropColor);
            canvas.DrawBitmap(walkSource, 0f, 0f);

            DrawPawTrajectory(
                canvas, w, h, boneRig.FrontLeftLeg, boneRig, profile, profile.FrontLeftPhaseOffset, meshDeformer, samples);
            DrawPawTrajectory(
                canvas, w, h, boneRig.FrontRightLeg, boneRig, profile, profile.FrontRightPhaseOffset, meshDeformer, samples);
            DrawPawTrajectory(
                canvas, w, h, boneRig.BackLeftLeg, boneRig, profile, profile.BackLeftPhaseOffset, meshDeformer, samples);
            DrawPawTrajectory(
                canvas, w, h, boneRig.BackRightLeg, boneRig, profile, profile.BackRightPhaseOffset, meshDeformer, samples);

            DrawLabeledPin(canvas, (float)(boneRig.Head.X * w), (float)(boneRig.Head.Y * h), PinFillColor, "Head");
            DrawLabeledPin(canvas, (float)(boneRig.Tail.X * w), (float)(boneRig.Tail.Y * h), PinFillColor, "Tail");
            DrawLabeledPin(canvas, (float)(boneRig.FrontLeftLeg.X * w), (float)(boneRig.FrontLeftLeg.Y * h), PivotColor, "FL");
            DrawLabeledPin(
                canvas,
                (float)(boneRig.FrontRightLeg.X * w),
                (float)(boneRig.FrontRightLeg.Y * h),
                EyeSocketColor,
                "FR");
            DrawLabeledPin(canvas, (float)(boneRig.BackLeftLeg.X * w), (float)(boneRig.BackLeftLeg.Y * h), EyeSocketColor, "BL");
            DrawLabeledPin(canvas, (float)(boneRig.BackRightLeg.X * w), (float)(boneRig.BackRightLeg.Y * h), PivotColor, "BR");

            DrawAnchorCrosshair(
                canvas,
                (float)(profile.AnchorPoint.X * w),
                (float)(profile.AnchorPoint.Y * h));

            return output;
        }
        catch
        {
            output.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Renders a Grid Sheet Diagnostic Overlay PNG showing cell grid boundaries, optional landmarks,
    /// and highlighted problem zones reported by <see cref="GridBakeDiagnostics.PerPairDiagnostics"/>.
    /// </summary>
    public SKBitmap RenderGridSheetOverlay(
        SKBitmap gridSheet,
        int columns,
        int rows,
        GridBakeDiagnostics? diagnostics,
        IReadOnlyList<GridFrameLandmarks>? landmarks = null)
    {
        ArgumentNullException.ThrowIfNull(gridSheet);

        int safeCols = Math.Max(1, columns);
        int safeRows = Math.Max(1, rows);
        int w = Math.Max(1, gridSheet.Width);
        int h = Math.Max(1, gridSheet.Height);

        var output = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        try
        {
            using var canvas = new SKCanvas(output);
            canvas.Clear(BackdropColor);
            canvas.DrawBitmap(gridSheet, 0f, 0f);

            using var gridPaint = new SKPaint
            {
                Color = SplitLineColor,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = GridStrokeWidth,
                IsAntialias = true
            };

            float cellW = (float)w / safeCols;
            float cellH = (float)h / safeRows;

            for (int c = 1; c < safeCols; c++)
            {
                float x = c * cellW;
                canvas.DrawLine(x, 0f, x, h, gridPaint);
            }

            for (int r = 1; r < safeRows; r++)
            {
                float y = r * cellH;
                canvas.DrawLine(0f, y, w, y, gridPaint);
            }

            if (landmarks is not null)
            {
                for (int i = 0; (i < landmarks.Count) && (i < safeCols * safeRows); i++)
                {
                    int col = i % safeCols;
                    int row = i / safeCols;
                    float ox = col * cellW;
                    float oy = row * cellH;
                    GridFrameLandmarks lm = landmarks[i].Clamp();
                    DrawAnchorCrosshair(canvas, ox + (float)(lm.Anchor.X * cellW), oy + (float)(lm.Anchor.Y * cellH));
                }
            }

            if (diagnostics is not null)
            {
                using var zoneFillPaint = new SKPaint
                {
                    Color = ProblemZoneFillColor,
                    Style = SKPaintStyle.Fill
                };
                using var zoneStrokePaint = new SKPaint
                {
                    Color = SeamGapColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = GridStrokeWidth
                };
                using var labelPaint = new SKPaint
                {
                    Color = SKColors.White,
                    TextSize = ProblemLabelTextSize,
                    IsAntialias = true
                };

                foreach (PairSynthesisDiagnostic pair in diagnostics.PerPairDiagnostics)
                {
                    if (pair.ProblemZones.Count == 0)
                    {
                        continue;
                    }

                    int cellIndex = pair.FromFrameIndex;
                    if ((cellIndex < 0) || (cellIndex >= safeCols * safeRows))
                    {
                        continue;
                    }

                    float cellLeft = (cellIndex % safeCols) * cellW;
                    float cellTop = (cellIndex / safeCols) * cellH;

                    foreach (WalkNormalizedRect zone in pair.ProblemZones)
                    {
                        var rect = new SKRect(
                            cellLeft + (float)(zone.Left * cellW),
                            cellTop + (float)(zone.Top * cellH),
                            cellLeft + (float)(zone.Right * cellW),
                            cellTop + (float)(zone.Bottom * cellH));
                        canvas.DrawRect(rect, zoneFillPaint);
                        canvas.DrawRect(rect, zoneStrokePaint);
                    }

                    string badge = $"P{pair.FromFrameIndex}->{pair.ToFrameIndex}";
                    canvas.DrawText(badge, cellLeft + 6f, cellTop + 16f, labelPaint);
                }
            }

            return output;
        }
        catch
        {
            output.Dispose();
            throw;
        }
    }

    private static void DrawPawTrajectory(
        SKCanvas canvas,
        int width,
        int height,
        WalkNormalizedPoint pawPin,
        WalkBoneRig boneRig,
        GaitProfile profile,
        double phaseOffset,
        WalkMeshDeformer deformer,
        int samples)
    {
        using var stancePaint = new SKPaint
        {
            Color = StanceTrajectoryColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2f,
            IsAntialias = true
        };
        using var swingPaint = new SKPaint
        {
            Color = SwingTrajectoryColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2f,
            IsAntialias = true
        };

        var points = new SKPoint[samples];
        var isStance = new bool[samples];

        for (int i = 0; i < samples; i++)
        {
            double phase = (double)i / samples;
            (double nx, double ny) = deformer.TransformNormalizedPoint(pawPin, boneRig, profile, phase);
            points[i] = new SKPoint((float)(nx * width), (float)(ny * height));

            double localPhase = GaitProfile.WrapPhase(phase - phaseOffset);
            isStance[i] = localPhase <= profile.DutyFactor;
        }

        for (int i = 0; i < samples; i++)
        {
            int next = (i + 1) % samples;
            canvas.DrawLine(points[i], points[next], isStance[i] ? stancePaint : swingPaint);
        }
    }

    private static void DrawLabeledPin(SKCanvas canvas, float x, float y, SKColor color, string label)
    {
        using var fillPaint = new SKPaint
        {
            Color = color,
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };
        using var strokePaint = new SKPaint
        {
            Color = SKColors.White,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.4f,
            IsAntialias = true
        };
        using var textPaint = new SKPaint
        {
            Color = SKColors.White,
            TextSize = 11f,
            IsAntialias = true
        };

        canvas.DrawCircle(x, y, 4.5f, fillPaint);
        canvas.DrawCircle(x, y, 4.5f, strokePaint);
        canvas.DrawText(label, x + 6f, y - 4f, textPaint);
    }

    private static void DrawAnchorCrosshair(SKCanvas canvas, float x, float y)
    {
        using var paint = new SKPaint
        {
            Color = AnchorPointColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2f,
            IsAntialias = true
        };
        using var textPaint = new SKPaint
        {
            Color = AnchorPointColor,
            TextSize = 11.5f,
            IsAntialias = true
        };

        const float arm = 8f;
        canvas.DrawLine(x - arm, y, x + arm, y, paint);
        canvas.DrawLine(x, y - arm, x, y + arm, paint);
        canvas.DrawCircle(x, y, 5f, paint);
        canvas.DrawText("Anchor", x + 8f, y + 4f, textPaint);
    }

    private static void DrawPivot(SKCanvas canvas, float x, float y)
    {
        using var paint = new SKPaint
        {
            Color = PivotColor,
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };
        canvas.DrawCircle(x, y, 4.5f, paint);
    }
}
