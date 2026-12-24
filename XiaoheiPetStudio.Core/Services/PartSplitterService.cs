using System;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Slices a cleaned transparent character bitmap into aligned articulated layers
/// (head, head core, left/right ears, body, tail) using normalized split guides
/// with overlapping, feathered joint margins so rotations never expose hard seams.
/// </summary>
public sealed class PartSplitterService
{
    private const double JointOverlapRatio = 0.045;
    private const double JointFeatherRatio = 0.025;
    private const int MinOverlapPixels = 3;
    private const int MinFeatherPixels = 2;

    public SplitPartSet Split(SKBitmap cleanedCharacter, PartSplitBounds bounds)
    {
        ArgumentNullException.ThrowIfNull(cleanedCharacter);
        ArgumentNullException.ThrowIfNull(bounds);

        if ((cleanedCharacter.Width <= 0) || (cleanedCharacter.Height <= 0))
        {
            throw new ArgumentException("Character bitmap must have positive dimensions.", nameof(cleanedCharacter));
        }

        PartSplitBounds clamped = bounds.Normalized();
        int width = cleanedCharacter.Width;
        int height = cleanedCharacter.Height;
        int totalPixels = width * height;

        int earBottomPx = (int)Math.Round(clamped.EarBottomY * (height - 1));
        int headBottomPx = (int)Math.Round(clamped.HeadBottomY * (height - 1));
        int leftEarRightPx = (int)Math.Round(clamped.LeftEarRightX * (width - 1));
        int rightEarLeftPx = (int)Math.Round(clamped.RightEarLeftX * (width - 1));
        int tailSplitPx = (int)Math.Round(clamped.TailSplitX * (width - 1));

        int overlapX = Math.Max(MinOverlapPixels, (int)Math.Round(width * JointOverlapRatio));
        int overlapY = Math.Max(MinOverlapPixels, (int)Math.Round(height * JointOverlapRatio));
        int featherX = Math.Max(MinFeatherPixels, (int)Math.Round(width * JointFeatherRatio));
        int featherY = Math.Max(MinFeatherPixels, (int)Math.Round(height * JointFeatherRatio));

        SKColor[] sourcePixels = cleanedCharacter.Pixels;
        var headPixels = new SKColor[totalPixels];
        var headCorePixels = new SKColor[totalPixels];
        var earLeftPixels = new SKColor[totalPixels];
        var earRightPixels = new SKColor[totalPixels];
        var bodyPixels = new SKColor[totalPixels];
        var tailPixels = new SKColor[totalPixels];

        for (int y = 0; y < height; y++)
        {
            int rowOffset = y * width;
            for (int x = 0; x < width; x++)
            {
                int index = rowOffset + x;
                SKColor pixel = sourcePixels[index];
                if (pixel.Alpha == 0)
                {
                    continue;
                }

                // Full head layer (head core + both ears) with soft feathered chin overlap.
                double headBottomAlpha = ComputeUpperMaskAlpha(y, headBottomPx, featherY);
                if (headBottomAlpha > 0.0)
                {
                    headPixels[index] = ScaleAlpha(pixel, headBottomAlpha);

                    // Left ear extends slightly down/right behind head core with feathered root.
                    double leftEarYAlpha = ComputeUpperMaskAlpha(y, earBottomPx + overlapY, featherY);
                    double leftEarXAlpha = ComputeUpperMaskAlpha(x, leftEarRightPx + overlapX, featherX);
                    double leftEarAlpha = Math.Min(headBottomAlpha, Math.Min(leftEarYAlpha, leftEarXAlpha));
                    if (leftEarAlpha > 0.0)
                    {
                        earLeftPixels[index] = ScaleAlpha(pixel, leftEarAlpha);
                    }

                    // Right ear extends slightly down/left behind head core with feathered root.
                    double rightEarYAlpha = ComputeUpperMaskAlpha(y, earBottomPx + overlapY, featherY);
                    double rightEarXAlpha = ComputeLowerMaskAlpha(x, rightEarLeftPx - overlapX, featherX);
                    double rightEarAlpha = Math.Min(headBottomAlpha, Math.Min(rightEarYAlpha, rightEarXAlpha));
                    if (rightEarAlpha > 0.0)
                    {
                        earRightPixels[index] = ScaleAlpha(pixel, rightEarAlpha);
                    }

                    // Head core excludes the upper-outer ear regions with a soft feathered boundary.
                    double inLeftEarCore = Math.Min(
                        ComputeUpperMaskAlpha(y, earBottomPx, featherY),
                        ComputeUpperMaskAlpha(x, leftEarRightPx, featherX));
                    double inRightEarCore = Math.Min(
                        ComputeUpperMaskAlpha(y, earBottomPx, featherY),
                        ComputeLowerMaskAlpha(x, rightEarLeftPx, featherX));
                    double earExclusion = Math.Max(inLeftEarCore, inRightEarCore);
                    double headCoreAlpha = headBottomAlpha * (1.0 - earExclusion);
                    if (headCoreAlpha > 0.0)
                    {
                        headCorePixels[index] = ScaleAlpha(pixel, headCoreAlpha);
                    }
                }

                // Body extends upward into the neck underneath the head so head tilt never opens a crack.
                double bodyTopAlpha = ComputeLowerMaskAlpha(y, headBottomPx - overlapY, featherY);
                if (bodyTopAlpha > 0.0)
                {
                    double bodyRightAlpha = ComputeUpperMaskAlpha(x, tailSplitPx, featherX);
                    double bodyAlpha = Math.Min(bodyTopAlpha, bodyRightAlpha);
                    if (bodyAlpha > 0.0)
                    {
                        bodyPixels[index] = ScaleAlpha(pixel, bodyAlpha);
                    }

                    // Tail extends leftward into the hip underneath the body so tail wag never opens a crack.
                    double tailLeftAlpha = ComputeLowerMaskAlpha(x, tailSplitPx - overlapX, featherX);
                    double tailAlpha = Math.Min(ComputeLowerMaskAlpha(y, headBottomPx, featherY), tailLeftAlpha);
                    if (tailAlpha > 0.0)
                    {
                        tailPixels[index] = ScaleAlpha(pixel, tailAlpha);
                    }
                }
            }
        }

        return new SplitPartSet(
            CreateBitmap(width, height, headPixels),
            CreateBitmap(width, height, headCorePixels),
            CreateBitmap(width, height, earLeftPixels),
            CreateBitmap(width, height, earRightPixels),
            CreateBitmap(width, height, bodyPixels),
            CreateBitmap(width, height, tailPixels));
    }

    private static double ComputeUpperMaskAlpha(int coord, int boundary, int feather)
    {
        if (coord <= boundary)
        {
            return 1.0;
        }

        int beyond = coord - boundary;
        if (beyond >= feather)
        {
            return 0.0;
        }

        return 1.0 - ((double)beyond / feather);
    }

    private static double ComputeLowerMaskAlpha(int coord, int boundary, int feather)
    {
        if (coord >= boundary)
        {
            return 1.0;
        }

        int before = boundary - coord;
        if (before >= feather)
        {
            return 0.0;
        }

        return 1.0 - ((double)before / feather);
    }

    private static SKColor ScaleAlpha(SKColor pixel, double factor)
    {
        if (factor >= 0.999)
        {
            return pixel;
        }

        byte scaled = (byte)Math.Clamp((int)Math.Round(pixel.Alpha * factor), 0, 255);
        return new SKColor(pixel.Red, pixel.Green, pixel.Blue, scaled);
    }

    private static SKBitmap CreateBitmap(int width, int height, SKColor[] pixels)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        bitmap.Pixels = pixels;
        return bitmap;
    }
}
