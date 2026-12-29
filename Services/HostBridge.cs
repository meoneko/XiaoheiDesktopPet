using System.Text.Json;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

public sealed class HostBridge : IDisposable
{
    private const int ProtocolVersion = 1;
    private const string DeskReadyType = "desk_ready";
    private const string SettingsSyncType = "settings_sync";
    private const string ErrorType = "bridge_error";
    private const string MalformedReason = "malformed";
    private const string UnknownTypeReason = "unknown_type";
    private const string UnknownVersionReason = "unknown_version";

    private readonly SettingsStore _settings;
    private readonly Func<PetSkin> _skin;
    private readonly Action<string> _send;

    public HostBridge(SettingsStore settings, Func<PetSkin> skin, Action<string> send)
    {
        _settings = settings;
        _skin = skin;
        _send = send;
        settings.Changed += OnSettingsChanged;
    }

    public void Dispose() => _settings.Changed -= OnSettingsChanged;

    public void Receive(string json)
    {
        (string? type, bool isKnownVersion) = ReadEnvelope(json);

        // Never answered, so that two sides cannot answer each other forever.
        if (type == ErrorType)
        {
            return;
        }

        if (type == null)
        {
            Refuse(MalformedReason, string.Empty);
        }
        else if (!isKnownVersion)
        {
            Refuse(UnknownVersionReason, type);
        }
        else if (type != DeskReadyType)
        {
            Refuse(UnknownTypeReason, type);
        }
        else
        {
            SendSettings();
        }
    }

    private static (string? Type, bool IsKnownVersion) ReadEnvelope(string json)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement message = document.RootElement;
            if ((message.ValueKind != JsonValueKind.Object)
                || !message.TryGetProperty("type", out JsonElement type)
                || (type.ValueKind != JsonValueKind.String))
            {
                return (null, false);
            }

            bool isKnownVersion = message.TryGetProperty("version", out JsonElement version)
                && (version.ValueKind == JsonValueKind.Number)
                && version.TryGetInt32(out int number)
                && (number == ProtocolVersion);
            return (type.GetString(), isKnownVersion);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // The second is text holding half of a surrogate pair, which parses but cannot be read.
            return (null, false);
        }
    }

    private void OnSettingsChanged(PetSettings previous, PetSettings current)
    {
        if (current.SkinId != previous.SkinId)
        {
            SendSettings();
        }
    }

    public void SendSettings()
        => Send(SettingsSyncType, new JsonObject { ["skin"] = Describe(_skin()) });

    private static JsonObject Describe(PetSkin skin)
    {
        var description = new JsonObject
        {
            ["id"] = skin.Id,
            ["name"] = skin.Name,
            ["fur"] = Hex(skin.BodyColor),
            ["innerEar"] = Hex(skin.InnerEarColor),
            ["pupil"] = Hex(skin.PupilColor),
            ["blush"] = Hex(skin.BlushColor)
        };
        if (skin.HasTabbyStripes)
        {
            description["stripe"] = Hex(skin.StripeColor);
        }

        if (skin.HasCalicoPatches)
        {
            description["patchA"] = Hex(skin.PatchColorA);
            description["patchB"] = Hex(skin.PatchColorB);
        }

        return description;
    }

    private static string Hex(Color color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";

    private void Refuse(string reason, string type)
        => Send(ErrorType, new JsonObject { ["reason"] = reason, ["type"] = type });

    private void Send(string type, JsonObject payload)
    {
        var message = new JsonObject { ["version"] = ProtocolVersion, ["type"] = type, ["payload"] = payload };
        _send(message.ToJsonString());
    }
}
