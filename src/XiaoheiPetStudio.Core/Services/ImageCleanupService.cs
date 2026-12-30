using System;
using System.Collections.Generic;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Headless SkiaSharp image-cleanup pipeline providing border-seeded flood-fill background
/// removal, multi-pass anti-halo edge de-fringing, tight cropping, and cubic downscaling.
/// </summary>
public sealed class ImageCleanupService
{
    private const byte OpaqueBorderThreshold = 200;
    private const byte InteriorSampleAlphaThreshold = 180;
    private const int ColorBucketShift = 4;
    private const double AntiHaloHardClearRatio = 0.55;
    private const double InteriorBlendWeight = 0.65;

    private static readonly (int Dx, int Dy)[] CardinalOffsets =
    {
        (-1, 0),
        (1, 0),
        (0, -1),
        (0, 1)
    };

    private static readonly (int Dx, int Dy)[] EightWayOffsets =
    {
        (-1, -1), (0, -1), (1, -1),
        (-1, 0),           (1, 0),
        (-1, 1),  (0, 1),  (1, 1)
    };

    /// <summary>
    /// Runs the configured cleanup, tight-cropping, and downscaling steps on a source bitmap.
    /// Returns a newly allocated unpremultiplied BGRA8888 bitmap owned by the caller.
    /// </summary>
    public SKBitmap Process(SKBitmap source, ImageCleanupOptions? options = null)
        => Process(source, options, wantedArea: null, out _);

    public SKBitmap Process(SKBitmap source, ImageCleanupOptions options, out SKRectI area)
        => Process(source, options, wantedArea: null, out area);

    /// <summary>
    /// Cleans one part. A body layer on the same canvas as the character is cut to the same
    /// <paramref name="characterArea"/>, or it would no longer lie over the layers split from the character.
    /// </summary>
    public SKBitmap ProcessPart(
        CharacterPartKind kind,
        PartImageSource part,
        ImageCleanupOptions options,
        SKBitmap? character,
        SKRectI characterArea)
    {
        bool sharesCanvas = CharacterPartCatalog.IsBodyLayer(kind) && !characterArea.IsEmpty
            && (character?.Width == part.Bitmap.Width) && (character.Height == part.Bitmap.Height);
        ImageCleanupOptions partOptions = options.ForPart(kind, part.RequiresBackgroundRemoval);
        return Process(part.Bitmap, partOptions, sharesCanvas ? characterArea : null, out _);
    }

    private static SKBitmap Process(SKBitmap source, ImageCleanupOptions? options, SKRectI? wantedArea, out SKRectI area)
    {
        ArgumentNullException.ThrowIfNull(source);

        if ((source.Width <= 0) || (source.Height <= 0))
        {
            throw new ArgumentException("Source bitmap must have positive dimensions.", nameof(source));
        }

        ImageCleanupOptions effectiveOptions = options ?? new ImageCleanupOptions();
        using SKBitmap working = ConvertToUnpremulBgra(source);

        if (!effectiveOptions.SkipBackgroundRemoval)
        {
            RemoveBackgroundAndDefringe(working, effectiveOptions);
        }

        // A picture that reaches out of the wanted area is not from the same drawing, and would lose that part.
        bool fitsWantedArea = wantedArea?.Contains(FindContent(working, effectiveOptions.AlphaCutoff, 0)) == true;
        SKRectI ownArea = effectiveOptions.CropToContentBounds
            ? FindContent(working, effectiveOptions.AlphaCutoff, effectiveOptions.CropPaddingPixels)
            : SKRectI.Create(working.Width, working.Height);
        area = fitsWantedArea ? wantedArea!.Value : ownArea;
        SKBitmap cropped = Crop(working, area);

        if (!NeedsDownscale(cropped.Width, cropped.Height, effectiveOptions))
        {
            return cropped;
        }

        try
        {
            return DownscaleHighQuality(cropped, effectiveOptions);
        }
        finally
        {
            cropped.Dispose();
        }
    }

    private static SKBitmap ConvertToUnpremulBgra(SKBitmap source)
    {
        var info = new SKImageInfo(source.Width, source.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        var copy = new SKBitmap(info);
        if (source.CopyTo(copy, SKColorType.Bgra8888))
        {
            // Ensure alpha type is unpremultiplied when reading straight RGB values.
            if (source.AlphaType == SKAlphaType.Unpremul)
            {
                return copy;
            }
        }

        // Convert premultiplied or non-standard formats via pixel readback into Unpremul target.
        using SKImage image = SKImage.FromBitmap(source);
        using SKPixmap pixmap = copy.PeekPixels();
        image.ReadPixels(pixmap, 0, 0);
        return copy;
    }

    private static SKBitmap Crop(SKBitmap source, SKRectI area)
    {
        if (area.IsEmpty)
        {
            var empty = new SKBitmap(1, 1, SKColorType.Bgra8888, SKAlphaType.Unpremul);
            empty.Erase(SKColors.Transparent);
            return empty;
        }

        using var part = new SKBitmap();
        source.ExtractSubset(part, area);
        return part.Copy();
    }

    private static void RemoveBackgroundAndDefringe(SKBitmap bitmap, ImageCleanupOptions options)
    {
        int width = bitmap.Width;
        int height = bitmap.Height;
        SKColor[] pixels = bitmap.Pixels;

        if (!TryDetectBorderBackgroundColor(pixels, width, height, out SKColor backgroundColor))
        {
            return;
        }

        FloodFillFromBorders(
            pixels,
            width,
            height,
            backgroundColor,
            options.BackgroundColorTolerance,
            options.AlphaCutoff);

        for (int pass = 0; pass < options.AntiHaloPasses; pass++)
        {
            ApplyAntiHaloPass(
                pixels,
                width,
                height,
                backgroundColor,
                options.AntiHaloColorTolerance,
                options.AlphaCutoff);
        }

        bitmap.Pixels = pixels;
    }

    private static bool TryDetectBorderBackgroundColor(
        SKColor[] pixels,
        int width,
        int height,
        out SKColor backgroundColor)
    {
        var bucketCounts = new Dictionary<int, (int Count, long SumR, long SumG, long SumB)>();
        int sampledCount = 0;
        int opaqueCount = 0;

        void SampleBorderPixel(int x, int y)
        {
            SKColor c = pixels[(y * width) + x];
            sampledCount++;
            if (c.Alpha < OpaqueBorderThreshold)
            {
                return;
            }

            opaqueCount++;

            int key = ((c.Red >> ColorBucketShift) << 8)
                | ((c.Green >> ColorBucketShift) << 4)
                | (c.Blue >> ColorBucketShift);

            if (bucketCounts.TryGetValue(key, out var entry))
            {
                bucketCounts[key] = (entry.Count + 1, entry.SumR + c.Red, entry.SumG + c.Green, entry.SumB + c.Blue);
            }
            else
            {
                bucketCounts[key] = (1, c.Red, c.Green, c.Blue);
            }
        }

        for (int x = 0; x < width; x++)
        {
            SampleBorderPixel(x, 0);
            if (height > 1)
            {
                SampleBorderPixel(x, height - 1);
            }
        }

        for (int y = 1; y < height - 1; y++)
        {
            SampleBorderPixel(0, y);
            if (width > 1)
            {
                SampleBorderPixel(width - 1, y);
            }
        }

        // On a mostly clear border the background is already gone, and what is opaque there is the character.
        if ((opaqueCount * 2) <= sampledCount)
        {
            backgroundColor = SKColors.Transparent;
            return false;
        }

        (int Count, long SumR, long SumG, long SumB) dominant = default;
        foreach (var entry in bucketCounts.Values)
        {
            if (entry.Count > dominant.Count)
            {
                dominant = entry;
            }
        }

        byte avgR = (byte)(dominant.SumR / dominant.Count);
        byte avgG = (byte)(dominant.SumG / dominant.Count);
        byte avgB = (byte)(dominant.SumB / dominant.Count);
        backgroundColor = new SKColor(avgR, avgG, avgB, 255);
        return true;
    }

    private static void FloodFillFromBorders(
        SKColor[] pixels,
        int width,
        int height,
        SKColor backgroundColor,
        int tolerance,
        byte alphaCutoff)
    {
        double toleranceSquared = (double)tolerance * tolerance;
        var visited = new bool[width * height];
        var queue = new Queue<int>();

        void TrySeed(int x, int y)
        {
            int index = (y * width) + x;
            if (visited[index])
            {
                return;
            }

            SKColor pixel = pixels[index];
            if ((pixel.Alpha <= alphaCutoff) || IsWithinColorDistance(pixel, backgroundColor, toleranceSquared))
            {
                visited[index] = true;
                queue.Enqueue(index);
            }
        }

        for (int x = 0; x < width; x++)
        {
            TrySeed(x, 0);
            TrySeed(x, height - 1);
        }

        for (int y = 1; y < height - 1; y++)
        {
            TrySeed(0, y);
            TrySeed(width - 1, y);
        }

        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            pixels[current] = SKColors.Transparent;

            int cx = current % width;
            int cy = current / width;

            foreach ((int dx, int dy) in CardinalOffsets)
            {
                int nx = cx + dx;
                int ny = cy + dy;
                if ((nx < 0) || (nx >= width) || (ny < 0) || (ny >= height))
                {
                    continue;
                }

                int nextIndex = (ny * width) + nx;
                if (visited[nextIndex])
                {
                    continue;
                }

                SKColor neighbor = pixels[nextIndex];
                if ((neighbor.Alpha <= alphaCutoff) || IsWithinColorDistance(neighbor, backgroundColor, toleranceSquared))
                {
                    visited[nextIndex] = true;
                    queue.Enqueue(nextIndex);
                }
            }
        }
    }

    private static void ApplyAntiHaloPass(
        SKColor[] pixels,
        int width,
        int height,
        SKColor backgroundColor,
        int haloTolerance,
        byte alphaCutoff)
    {
        if (haloTolerance <= 0)
        {
            return;
        }

        var snapshot = (SKColor[])pixels.Clone();
        double hardClearDistance = haloTolerance * AntiHaloHardClearRatio;
        double toleranceSquared = (double)haloTolerance * haloTolerance;

        for (int y = 0; y < height; y++)
        {
            int rowOffset = y * width;
            for (int x = 0; x < width; x++)
            {
                int index = rowOffset + x;
                SKColor pixel = snapshot[index];
                if (pixel.Alpha <= alphaCutoff)
                {
                    continue;
                }

                if (!HasTransparentNeighbor(snapshot, width, height, x, y, alphaCutoff))
                {
                    continue;
                }

                double distance = Math.Sqrt(ColorDistanceSquared(pixel, backgroundColor));
                if (distance > haloTolerance)
                {
                    continue;
                }

                if (distance <= hardClearDistance)
                {
                    pixels[index] = SKColors.Transparent;
                    continue;
                }

                double blendFactor = (distance - hardClearDistance) / (haloTolerance - hardClearDistance);
                byte attenuatedAlpha = (byte)Math.Clamp((int)Math.Round(pixel.Alpha * blendFactor), 0, 255);

                SKColor decontaminated = TryGetInteriorNeighborColor(
                    snapshot,
                    width,
                    height,
                    x,
                    y,
                    backgroundColor,
                    toleranceSquared,
                    out SKColor interiorColor)
                    ? BlendRgb(pixel, interiorColor, InteriorBlendWeight, attenuatedAlpha)
                    : new SKColor(pixel.Red, pixel.Green, pixel.Blue, attenuatedAlpha);

                pixels[index] = decontaminated;
            }
        }
    }

    private static bool HasTransparentNeighbor(
        SKColor[] pixels,
        int width,
        int height,
        int x,
        int y,
        byte alphaCutoff)
    {
        foreach ((int dx, int dy) in EightWayOffsets)
        {
            int nx = x + dx;
            int ny = y + dy;
            if ((nx < 0) || (nx >= width) || (ny < 0) || (ny >= height))
            {
                return true;
            }

            if (pixels[(ny * width) + nx].Alpha <= alphaCutoff)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetInteriorNeighborColor(
        SKColor[] pixels,
        int width,
        int height,
        int x,
        int y,
        SKColor backgroundColor,
        double haloToleranceSquared,
        out SKColor interiorColor)
    {
        int sumR = 0;
        int sumG = 0;
        int sumB = 0;
        int count = 0;

        foreach ((int dx, int dy) in EightWayOffsets)
        {
            int nx = x + dx;
            int ny = y + dy;
            if ((nx < 0) || (nx >= width) || (ny < 0) || (ny >= height))
            {
                continue;
            }

            SKColor neighbor = pixels[(ny * width) + nx];
            if ((neighbor.Alpha < InteriorSampleAlphaThreshold)
                || IsWithinColorDistance(neighbor, backgroundColor, haloToleranceSquared))
            {
                continue;
            }

            sumR += neighbor.Red;
            sumG += neighbor.Green;
            sumB += neighbor.Blue;
            count++;
        }

        if (count == 0)
        {
            interiorColor = SKColors.Transparent;
            return false;
        }

        interiorColor = new SKColor((byte)(sumR / count), (byte)(sumG / count), (byte)(sumB / count), 255);
        return true;
    }

    private static SKColor BlendRgb(SKColor edgePixel, SKColor interiorColor, double interiorWeight, byte alpha)
    {
        double edgeWeight = 1.0 - interiorWeight;
        byte r = BlendChannel(edgePixel.Red, interiorColor.Red, edgeWeight, interiorWeight);
        byte g = BlendChannel(edgePixel.Green, interiorColor.Green, edgeWeight, interiorWeight);
        byte b = BlendChannel(edgePixel.Blue, interiorColor.Blue, edgeWeight, interiorWeight);
        return new SKColor(r, g, b, alpha);
    }

    private static byte BlendChannel(byte edgeValue, byte interiorValue, double edgeWeight, double interiorWeight)
    {
        double blended = (edgeValue * edgeWeight) + (interiorValue * interiorWeight);
        return (byte)Math.Clamp((int)Math.Round(blended), 0, 255);
    }

    private static SKRectI FindContent(SKBitmap source, byte alphaCutoff, int paddingPixels)
    {
        int width = source.Width;
        int height = source.Height;
        SKColor[] pixels = source.Pixels;

        int minX = width;
        int minY = height;
        int maxX = -1;
        int maxY = -1;

        for (int y = 0; y < height; y++)
        {
            int rowOffset = y * width;
            for (int x = 0; x < width; x++)
            {
                if (pixels[rowOffset + x].Alpha > alphaCutoff)
                {
                    if (x < minX)
                    {
                        minX = x;
                    }

                    if (x > maxX)
                    {
                        maxX = x;
                    }

                    if (y < minY)
                    {
                        minY = y;
                    }

                    if (y > maxY)
                    {
                        maxY = y;
                    }
                }
            }
        }

        if ((maxX < minX) || (maxY < minY))
        {
            return SKRectI.Empty;
        }

        int pad = Math.Max(0, paddingPixels);
        return new SKRectI(
            Math.Max(0, minX - pad),
            Math.Max(0, minY - pad),
            Math.Min(width, maxX + pad + 1),
            Math.Min(height, maxY + pad + 1));
    }

    private static bool NeedsDownscale(int width, int height, ImageCleanupOptions options)
    {
        bool exceedsWidth = options.TargetMaxWidth.HasValue
            && (options.TargetMaxWidth.Value > 0)
            && (width > options.TargetMaxWidth.Value);

        bool exceedsHeight = options.TargetMaxHeight.HasValue
            && (options.TargetMaxHeight.Value > 0)
            && (height > options.TargetMaxHeight.Value);

        return exceedsWidth || exceedsHeight;
    }

    private static SKBitmap DownscaleHighQuality(SKBitmap source, ImageCleanupOptions options)
    {
        double scaleX = (options.TargetMaxWidth.HasValue && (options.TargetMaxWidth.Value > 0))
            ? (double)options.TargetMaxWidth.Value / source.Width
            : 1.0;

        double scaleY = (options.TargetMaxHeight.HasValue && (options.TargetMaxHeight.Value > 0))
            ? (double)options.TargetMaxHeight.Value / source.Height
            : 1.0;

        double scale = Math.Min(1.0, Math.Min(scaleX, scaleY));
        int targetWidth = Math.Max(1, (int)Math.Round(source.Width * scale));
        int targetHeight = Math.Max(1, (int)Math.Round(source.Height * scale));

        var surfaceInfo = new SKImageInfo(targetWidth, targetHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(surfaceInfo);
        surface.Canvas.Clear(SKColors.Transparent);

        using SKImage sourceImage = SKImage.FromBitmap(source);
        var destRect = new SKRect(0, 0, targetWidth, targetHeight);
        using var paint = new SKPaint
        {
            FilterQuality = SKFilterQuality.High,
            IsAntialias = true
        };
        surface.Canvas.DrawImage(sourceImage, destRect, paint);
        surface.Canvas.Flush();

        using SKImage snapshot = surface.Snapshot();
        var resultInfo = new SKImageInfo(targetWidth, targetHeight, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        var result = new SKBitmap(resultInfo);
        using SKPixmap pixmap = result.PeekPixels();
        snapshot.ReadPixels(pixmap, 0, 0);
        return result;
    }

    private static bool IsWithinColorDistance(SKColor a, SKColor b, double maxDistanceSquared)
    {
        return ColorDistanceSquared(a, b) <= maxDistanceSquared;
    }

    private static double ColorDistanceSquared(SKColor a, SKColor b)
    {
        int dr = a.Red - b.Red;
        int dg = a.Green - b.Green;
        int db = a.Blue - b.Blue;
        return (dr * dr) + (dg * dg) + (db * db);
    }
}
