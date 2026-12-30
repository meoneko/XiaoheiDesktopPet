using System;
using System.IO;
using System.Text;
using System.Text.Json;
using SkiaSharp;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Atomic temp-file write helpers for JSON manifests and PNG bitmaps with guaranteed temp cleanup.
/// </summary>
internal static class AtomicFileWriter
{
    private const int PngQuality = 100;
    private static readonly UTF8Encoding Utf8WithoutBom = new(encoderShouldEmitUTF8Identifier: false);

    public static void WriteJson<T>(string targetPath, T value, JsonSerializerOptions options)
    {
        WriteFile(targetPath, tempPath =>
        {
            string json = JsonSerializer.Serialize(value, options);
            File.WriteAllText(tempPath, json, Utf8WithoutBom);
        });
    }

    public static void WriteBitmapAsPng(SKBitmap bitmap, string targetPath)
    {
        using SKImage image = SKImage.FromBitmap(bitmap);
        WriteImageAsPng(image, targetPath);
    }

    public static void WriteImageAsPng(SKImage image, string targetPath)
    {
        WriteFile(targetPath, tempPath =>
        {
            using SKData data = image.Encode(SKEncodedImageFormat.Png, PngQuality);
            using FileStream stream = File.Create(tempPath);
            data.SaveTo(stream);
        });
    }

    public static void WriteFile(string targetPath, Action<string> writeTempFile)
    {
        string? directory = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = targetPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            writeTempFile(tempPath);
            File.Move(tempPath, targetPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }
}
