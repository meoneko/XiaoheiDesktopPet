using System;
using System.Collections.Generic;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Evaluates split/rig quality by counting bright semi-transparent halo fringe pixels and
/// measuring exposed seam-gap pixels under +/-10 degree joint articulation.
/// </summary>
public sealed class SplitRigDiagnosticsService
{
    private const byte HaloMaxAlpha = 180;
    private const int HaloMinBrightness = 195;
    private const float TestArticulationDegrees = 10f;
    private const byte OpaqueThreshold = 160;
    private const byte GapAlphaThreshold = 48;
    private const int MaxRecordedGapPoints = 400;
    private const double JointBandRatio = 0.035; // +/-3.5% search band around split boundaries for seam cracks

    private readonly PartSplitterService _partSplitter;

    public SplitRigDiagnosticsService(PartSplitterService? partSplitter = null)
    {
        _partSplitter = partSplitter ?? new PartSplitterService();
    }

    public SplitRigDiagnosticsResult Analyze(
        SKBitmap cleanedCharacter,
        PartSplitBounds bounds,
        CharacterRigConfig rig,
        SplitPartSet? existingParts = null)
    {
        ArgumentNullException.ThrowIfNull(cleanedCharacter);
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentNullException.ThrowIfNull(rig);

        int haloPixels = CountHaloPixels(cleanedCharacter);

        SplitPartSet? ownedParts = null;
        try
        {
            SplitPartSet parts = existingParts ?? (ownedParts = _partSplitter.Split(cleanedCharacter, bounds));
            List<SKPoint> gapPoints = MeasureArticulatedSeamGaps(
                cleanedCharacter,
                parts,
                bounds.Normalized(),
                rig,
                out int seamGapPixels);

            return new SplitRigDiagnosticsResult
            {
                SeamGap = seamGapPixels,
                HaloPixelCount = haloPixels,
                SeamGapPoints = gapPoints
            };
        }
        finally
        {
            ownedParts?.Dispose();
        }
    }

    private static int CountHaloPixels(SKBitmap bitmap)
    {
        SKColor[] pixels = bitmap.Pixels;
        int count = 0;

        for (int i = 0; i < pixels.Length; i++)
        {
            SKColor c = pixels[i];
            if ((c.Alpha == 0) || (c.Alpha >= HaloMaxAlpha))
            {
                continue;
            }

            int brightness = (c.Red + c.Green + c.Blue) / 3;
            if (brightness >= HaloMinBrightness)
            {
                count++;
            }
        }

        return count;
    }

    private static List<SKPoint> MeasureArticulatedSeamGaps(
        SKBitmap cleanedCharacter,
        SplitPartSet parts,
        PartSplitBounds bounds,
        CharacterRigConfig rig,
        out int seamGapPixels)
    {
        int width = cleanedCharacter.Width;
        int height = cleanedCharacter.Height;

        using var rotatedPos = RenderArticulated(parts, rig, width, height, TestArticulationDegrees);
        using var rotatedNeg = RenderArticulated(parts, rig, width, height, -TestArticulationDegrees);

        SKColor[] basePixels = cleanedCharacter.Pixels;
        SKColor[] posPixels = rotatedPos.Pixels;
        SKColor[] negPixels = rotatedNeg.Pixels;

        int earY = (int)Math.Round(bounds.EarBottomY * (height - 1));
        int headY = (int)Math.Round(bounds.HeadBottomY * (height - 1));
        int leftEarX = (int)Math.Round(bounds.LeftEarRightX * (width - 1));
        int rightEarX = (int)Math.Round(bounds.RightEarLeftX * (width - 1));
        int tailX = (int)Math.Round(bounds.TailSplitX * (width - 1));
        int bandRadiusY = Math.Max(4, (int)Math.Round(height * JointBandRatio));
        int bandRadiusX = Math.Max(4, (int)Math.Round(width * JointBandRatio));

        seamGapPixels = 0;
        var gapPoints = new List<SKPoint>();

        for (int y = 2; y < height - 2; y++)
        {
            bool nearHorizontalJoint = (Math.Abs(y - headY) <= bandRadiusY) || (Math.Abs(y - earY) <= bandRadiusY);
            bool inEarVerticalBand = y <= (earY + bandRadiusY);
            int rowOffset = y * width;

            for (int x = 2; x < width - 2; x++)
            {
                bool nearTailJoint = (y >= (headY - bandRadiusY)) && (Math.Abs(x - tailX) <= bandRadiusX);
                bool nearEarVerticalJoint = inEarVerticalBand
                    && ((Math.Abs(x - leftEarX) <= bandRadiusX) || (Math.Abs(x - rightEarX) <= bandRadiusX));
                if (!nearHorizontalJoint && !nearTailJoint && !nearEarVerticalJoint)
                {
                    continue;
                }

                int idx = rowOffset + x;
                if (basePixels[idx].Alpha < OpaqueThreshold)
                {
                    continue;
                }

                // Require interior pixel (neighbors also opaque) so outer contour shifts aren't counted as seam cracks.
                if ((basePixels[idx - 1].Alpha < OpaqueThreshold)
                    || (basePixels[idx + 1].Alpha < OpaqueThreshold)
                    || (basePixels[idx - width].Alpha < OpaqueThreshold)
                    || (basePixels[idx + width].Alpha < OpaqueThreshold))
                {
                    continue;
                }

                bool hasGap = (posPixels[idx].Alpha < GapAlphaThreshold)
                    || (negPixels[idx].Alpha < GapAlphaThreshold);
                if (hasGap)
                {
                    seamGapPixels++;
                    if (gapPoints.Count < MaxRecordedGapPoints)
                    {
                        gapPoints.Add(new SKPoint(x, y));
                    }
                }
            }
        }

        return gapPoints;
    }

    private static SKBitmap RenderArticulated(
        SplitPartSet parts,
        CharacterRigConfig rig,
        int width,
        int height,
        float angleSign)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);

        using var paint = new SKPaint { FilterQuality = SKFilterQuality.Low, IsAntialias = true };

        DrawRotated(canvas, parts.MainTail, rig.TailPivotX, rig.TailPivotY, angleSign, width, height, paint);
        canvas.DrawBitmap(parts.MainBody, 0f, 0f, paint);

        canvas.Save();
        canvas.RotateDegrees(angleSign, (float)(rig.NeckPivotX * width), (float)(rig.NeckPivotY * height));
        DrawRotated(canvas, parts.MainEarLeft, rig.EarLeftPivotX, rig.EarLeftPivotY, -angleSign, width, height, paint);
        DrawRotated(canvas, parts.MainEarRight, rig.EarRightPivotX, rig.EarRightPivotY, angleSign, width, height, paint);
        canvas.DrawBitmap(parts.MainHeadCore, 0f, 0f, paint);
        canvas.Restore();

        return bitmap;
    }

    private static void DrawRotated(
        SKCanvas canvas,
        SKBitmap layer,
        double pivotX,
        double pivotY,
        float degrees,
        int width,
        int height,
        SKPaint paint)
    {
        canvas.Save();
        canvas.RotateDegrees(degrees, (float)(pivotX * width), (float)(pivotY * height));
        canvas.DrawBitmap(layer, 0f, 0f, paint);
        canvas.Restore();
    }
}
