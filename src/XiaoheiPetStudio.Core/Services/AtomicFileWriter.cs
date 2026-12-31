using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using SkiaSharp;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Atomic temp-file write helpers for JSON manifests and PNG bitmaps with guaranteed temp cleanup.
/// </summary>
internal static class AtomicFileWriter
{
    private const int PngQuality = 100;
    // One second in all: a virus scanner is done long before, and a file that stays locked is still reported.
    private const int MoveAttempts = 20;
    private const int MoveRetryMilliseconds = 50;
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

    /// <summary>
    /// Moves a file over another one. Windows refuses while any program has one of them open, as a virus
    /// scanner does for a moment with a file that was just written, so a refused move is tried again.
    /// </summary>
    public static void Move(string source, string target)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(source, target, overwrite: true);
                return;
            }
            catch (Exception error) when ((attempt < MoveAttempts)
                && (error is IOException or UnauthorizedAccessException)
                && File.Exists(source))
            {
                Thread.Sleep(MoveRetryMilliseconds);
            }
        }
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
            Move(tempPath, targetPath);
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
