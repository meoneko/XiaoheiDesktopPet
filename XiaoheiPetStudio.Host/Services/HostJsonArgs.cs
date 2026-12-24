using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using SkiaSharp;
using XiaoheiPetStudio.Host.Models;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Shared JSON argument parsing, response construction, and atomic PNG output helpers
/// for Studio Host command handlers.
/// </summary>
internal static class HostJsonArgs
{
    private const int PngQuality = 100;

    public static HostCommandResponse Ok(object payload, string? inlineImagePath = null)
    {
        return new HostCommandResponse
        {
            Success = true,
            Payload = JsonSerializer.SerializeToElement(payload, StudioHostDispatcher.JsonOptions),
            InlineImagePath = inlineImagePath
        };
    }

    public static HostCommandResponse Fail(string error)
    {
        return new HostCommandResponse
        {
            Success = false,
            Error = error
        };
    }

    public static HostCommandResponse FailWithPayload(string error, object payload)
    {
        return new HostCommandResponse
        {
            Success = false,
            Error = error,
            Payload = JsonSerializer.SerializeToElement(payload, StudioHostDispatcher.JsonOptions)
        };
    }

    public static string RequireString(JsonElement args, string propertyName)
    {
        string? value = GetString(args, propertyName);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"Missing required argument '{propertyName}'.");
        }

        return value;
    }

    public static string? GetString(JsonElement args, string propertyName)
    {
        if ((args.ValueKind != JsonValueKind.Object)
            || !args.TryGetProperty(propertyName, out JsonElement prop))
        {
            return null;
        }

        return prop.ValueKind == JsonValueKind.String ? prop.GetString() : prop.ToString();
    }

    public static int? GetNullableInt(JsonElement args, string propertyName, int? defaultValue)
    {
        if ((args.ValueKind != JsonValueKind.Object)
            || !args.TryGetProperty(propertyName, out JsonElement prop))
        {
            return defaultValue;
        }

        if (prop.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if ((prop.ValueKind == JsonValueKind.Number) && prop.TryGetInt32(out int intVal))
        {
            return intVal;
        }

        if ((prop.ValueKind == JsonValueKind.String) && int.TryParse(prop.GetString(), out int parsed))
        {
            return parsed;
        }

        return defaultValue;
    }

    public static int GetInt(JsonElement args, string propertyName, int defaultValue)
    {
        if ((args.ValueKind != JsonValueKind.Object)
            || !args.TryGetProperty(propertyName, out JsonElement prop))
        {
            return defaultValue;
        }

        if ((prop.ValueKind == JsonValueKind.Number) && prop.TryGetInt32(out int intVal))
        {
            return intVal;
        }

        if ((prop.ValueKind == JsonValueKind.String) && int.TryParse(prop.GetString(), out int parsed))
        {
            return parsed;
        }

        return defaultValue;
    }

    public static byte GetByte(JsonElement args, string propertyName, byte defaultValue)
    {
        int value = GetInt(args, propertyName, defaultValue);
        return (byte)Math.Clamp(value, 0, 255);
    }

    public static double GetDouble(JsonElement args, string propertyName, double defaultValue)
    {
        if ((args.ValueKind != JsonValueKind.Object)
            || !args.TryGetProperty(propertyName, out JsonElement prop))
        {
            return defaultValue;
        }

        if ((prop.ValueKind == JsonValueKind.Number) && prop.TryGetDouble(out double val))
        {
            return val;
        }

        if ((prop.ValueKind == JsonValueKind.String)
            && double.TryParse(
                prop.GetString(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double parsed))
        {
            return parsed;
        }

        return defaultValue;
    }

    public static bool GetBool(JsonElement args, string propertyName, bool defaultValue)
    {
        if ((args.ValueKind != JsonValueKind.Object)
            || !args.TryGetProperty(propertyName, out JsonElement prop))
        {
            return defaultValue;
        }

        if (prop.ValueKind == JsonValueKind.True)
        {
            return true;
        }

        if (prop.ValueKind == JsonValueKind.False)
        {
            return false;
        }

        if ((prop.ValueKind == JsonValueKind.String) && bool.TryParse(prop.GetString(), out bool parsed))
        {
            return parsed;
        }

        return defaultValue;
    }

    public static void WritePngAtomically(SKBitmap bitmap, string targetPath)
    {
        string? dir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string tempPath = targetPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using SKImage image = SKImage.FromBitmap(bitmap);
            using SKData data = image.Encode(SKEncodedImageFormat.Png, PngQuality);
            using (FileStream stream = File.Create(tempPath))
            {
                data.SaveTo(stream);
            }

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
