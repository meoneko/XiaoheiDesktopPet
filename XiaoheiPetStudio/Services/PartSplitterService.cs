using System;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Slices a cleaned transparent character bitmap into aligned articulated layers
/// (head, head core, left/right ears, body, tail) using normalized split guides.
/// </summary>
public sealed class PartSplitterService
{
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

                if (y <= headBottomPx)
                {
                    headPixels[index] = pixel;
                    bool inEarBand = y <= earBottomPx;
                    bool inLeftEar = inEarBand && (x <= leftEarRightPx);
                    bool inRightEar = inEarBand && (x >= rightEarLeftPx);

                    if (inLeftEar)
                    {
                        earLeftPixels[index] = pixel;
                    }
                    else if (inRightEar)
                    {
                        earRightPixels[index] = pixel;
                    }
                    else
                    {
                        headCorePixels[index] = pixel;
                    }
                }
                else
                {
                    if (x >= tailSplitPx)
                    {
                        tailPixels[index] = pixel;
                    }
                    else
                    {
                        bodyPixels[index] = pixel;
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

    private static SKBitmap CreateBitmap(int width, int height, SKColor[] pixels)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        bitmap.Pixels = pixels;
        return bitmap;
    }
}
