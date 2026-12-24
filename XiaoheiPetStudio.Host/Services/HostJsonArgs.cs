using System;
using System.Globalization;
using System.Text.Json;
using XiaoheiPetStudio.Host.Models;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Shared JSON argument parsing and response helpers for Studio Host command handlers.
/// </summary>
internal static class HostJsonArgs
{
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

    public static string? GetString(JsonElement args, string propertyName)
    {
        if ((args.ValueKind != JsonValueKind.Object)
            || !args.TryGetProperty(propertyName, out JsonElement prop))
        {
            return null;
        }

        return prop.ValueKind == JsonValueKind.String ? prop.GetString() : prop.ToString();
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
}
