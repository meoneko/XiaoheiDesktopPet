using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XiaoheiDesktopPet.Tests;

/// <summary>
/// Generates minimal valid transparent PNG files on disk for headless Seam 2 tests.
/// </summary>
internal static class TestPngFactory
{
    public static void WriteSolidPng(string filePath, int width, int height, byte r = 40, byte g = 40, byte b = 45, byte a = 255)
    {
        string? directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        const double dpi = 96.0;
        var bitmap = new WriteableBitmap(width, height, dpi, dpi, PixelFormats.Bgra32, null);
        int stride = width * 4;
        byte[] pixels = new byte[stride * height];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = b;
            pixels[i + 1] = g;
            pixels[i + 2] = r;
            pixels[i + 3] = a;
        }

        bitmap.WritePixels(new Int32Rect(0, 0, width, height), pixels, stride, 0);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using var stream = File.Create(filePath);
        encoder.Save(stream);
    }
}
