using System;
using System.IO;
using SkiaSharp;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Resolves the repository's calico sample artwork under <c>.scratch/calico-samples/</c>,
/// falling back to synthetic painted calico fixtures only when that gitignored directory is absent.
/// </summary>
internal static class CalicoSampleArtworkProvider
{
    private const string SolutionFileName = "XiaoheiDesktopPet.sln";

    public static (string FrontPath, string MiniPath, string WalkPath) Resolve(string tempRoot)
    {
        string? repoRoot = TryFindRepoRoot();
        if (repoRoot is not null)
        {
            string samplesDir = Path.Combine(repoRoot, ".scratch", "calico-samples");
            if (Directory.Exists(samplesDir))
            {
                string front = Path.Combine(samplesDir, "calico_front.jpg");
                string mini = Path.Combine(samplesDir, "calico_mini.jpg");
                string walk = Path.Combine(samplesDir, "calico_side_walk.jpg");

                Assert.True(File.Exists(front), $"Missing sample artwork: {front}");
                Assert.True(File.Exists(mini), $"Missing sample artwork: {mini}");
                Assert.True(File.Exists(walk), $"Missing sample artwork: {walk}");
                return (front, mini, walk);
            }
        }

        string fallbackDir = Path.Combine(tempRoot, "fallback-calico-samples");
        Directory.CreateDirectory(fallbackDir);

        string fallbackFront = Path.Combine(fallbackDir, "calico_front.png");
        string fallbackMini = Path.Combine(fallbackDir, "calico_mini.png");
        string fallbackWalk = Path.Combine(fallbackDir, "calico_side_walk.png");

        WriteFallbackFront(fallbackFront);
        WriteFallbackMini(fallbackMini);
        WriteFallbackSideWalk(fallbackWalk);
        return (fallbackFront, fallbackMini, fallbackWalk);
    }

    private static string? TryFindRepoRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, SolutionFileName)))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        return null;
    }

    private static void WriteFallbackFront(string path)
    {
        using var bmp = new SKBitmap(256, 256, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.White);

        using var cream = new SKPaint { Color = new SKColor(246, 239, 224, 255), IsAntialias = true };
        using var orange = new SKPaint { Color = new SKColor(225, 160, 92, 255), IsAntialias = true };
        using var dark = new SKPaint { Color = new SKColor(45, 40, 38, 255), IsAntialias = true };

        canvas.DrawOval(128f, 178f, 64f, 54f, cream);
        canvas.DrawCircle(128f, 102f, 62f, cream);
        canvas.DrawCircle(88f, 76f, 26f, orange);
        canvas.DrawCircle(164f, 76f, 26f, dark);
        canvas.DrawCircle(95f, 107f, 12f, dark);
        canvas.DrawCircle(161f, 107f, 12f, dark);

        SavePng(bmp, path);
    }

    private static void WriteFallbackMini(string path)
    {
        using var bmp = new SKBitmap(256, 256, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.White);

        using var cream = new SKPaint { Color = new SKColor(246, 239, 224, 255), IsAntialias = true };
        using var dark = new SKPaint { Color = new SKColor(42, 38, 36, 255), IsAntialias = true };

        canvas.DrawCircle(128f, 128f, 76f, cream);
        canvas.DrawCircle(95f, 123f, 14f, dark);
        canvas.DrawCircle(161f, 123f, 14f, dark);

        SavePng(bmp, path);
    }

    private static void WriteFallbackSideWalk(string path)
    {
        using var bmp = new SKBitmap(256, 256, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.White);

        using var cream = new SKPaint { Color = new SKColor(246, 239, 224, 255), IsAntialias = true };
        using var orange = new SKPaint { Color = new SKColor(225, 160, 92, 255), IsAntialias = true };
        using var dark = new SKPaint { Color = new SKColor(48, 42, 40, 255), IsAntialias = true };

        canvas.DrawOval(128f, 138f, 64f, 36f, cream);
        canvas.DrawCircle(186f, 102f, 34f, orange);
        canvas.DrawOval(54f, 106f, 22f, 12f, dark);
        canvas.DrawRect(84f, 164f, 16f, 52f, cream);
        canvas.DrawRect(108f, 164f, 16f, 52f, orange);
        canvas.DrawRect(142f, 164f, 16f, 52f, cream);
        canvas.DrawRect(166f, 164f, 16f, 52f, dark);

        SavePng(bmp, path);
    }

    private static void SavePng(SKBitmap bitmap, string path)
    {
        using SKImage img = SKImage.FromBitmap(bitmap);
        using SKData data = img.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream fs = File.Create(path);
        data.SaveTo(fs);
    }
}
