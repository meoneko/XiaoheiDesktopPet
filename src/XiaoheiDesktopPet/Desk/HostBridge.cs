using System.Text.Json;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Settings;
using PointF = System.Drawing.PointF;
using Size = System.Drawing.Size;

namespace XiaoheiDesktopPet.Desk;

public sealed class HostBridge : IDisposable
{
    private const int ProtocolVersion = 1;
    private const string DeskReadyType = "desk_ready";
    private const string SettingsSyncType = "settings_sync";
    private const string ErrorType = "bridge_error";
    private const string HitTestType = "hit_test";
    private const string HitTestResultType = "hit_test_result";
    private const string CatPettedType = "cat_petted";
    private const string MenuRequestedType = "menu_requested";
    private const string InputEventType = "input_event";
    private const string InputResetType = "input_reset";
    private const string TypedType = "typed";
    private const string PrivacyChangedType = "privacy_changed";
    private const string GameGuardChangedType = "game_guard_changed";
    private const string CompanionPoseType = "companion_pose";
    private const string LoadProgressType = "load_progress";
    private const string SaveProgressType = "save_progress";
    private const string ProgressSectionType = "progress_section";
    private const string SaveResultType = "save_result";
    private const string OpenActivityType = "open_activity";
    private const string CloseActivityType = "close_activity";
    private const string ActivityChangedType = "activity_changed";
    private const string RequestResizeType = "request_resize";
    private const string RequestPlaceType = "request_place";
    private const string RequestKeyboardType = "request_keyboard";
    private const string WandViewType = "wand_view";
    private const string CastsChangedType = "casts_changed";
    private const string SoundChangedType = "sound_changed";
    private const string CatZone = "cat";
    private const string DeskZone = "desk";
    private const string NoZone = "none";
    private const string MalformedReason = "malformed";
    private const string UnknownTypeReason = "unknown_type";
    private const string UnknownVersionReason = "unknown_version";

    private readonly SettingsStore _settings;
    private readonly Func<PetSkin> _skin;
    private readonly Action<string> _send;
    private readonly ActivityProgress _activities;

    // The number of the question and whether something of the desk is there.
    public event Action<int, bool>? HitTested;

    public event Action? CatPetted;

    public event Action? MenuRequested;

    public event Action? PageReady;

    // The activity, and whether the page now has it open.
    public event Action<string, bool>? ActivityReported;

    // At 100% zoom and scale. Not bounded here: the window bounds it.
    public event Action<Size>? ResizeRequested;

    // The corner the teaser wand wants the window at, counted as WandView counts. Not bounded here either.
    public event Action<PointF>? PlaceRequested;

    // Whether the piano's way of playing reads the keyboard.
    public event Action<bool>? KeyboardRequested;

    public HostBridge(SettingsStore settings, Func<PetSkin> skin, Action<string> send, ActivityProgress activities)
    {
        _settings = settings;
        _skin = skin;
        _send = send;
        _activities = activities;
        settings.Changed += OnSettingsChanged;
        activities.UnlocksChanged += OnUnlocksChanged;
        activities.Cleared += SendProgress;
        activities.CastsChanged += SendCasts;
    }

    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _activities.UnlocksChanged -= OnUnlocksChanged;
        _activities.Cleared -= SendProgress;
        _activities.CastsChanged -= SendCasts;
    }

    public void Receive(string json)
    {
        (string? type, bool isKnownVersion, JsonElement payload) = ReadEnvelope(json);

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
        else
        {
            Handle(type, payload);
        }
    }

    public void AskWhatIsAt(int question, PointF point)
        => Send(HitTestType, new JsonObject { ["id"] = question, ["x"] = point.X, ["y"] = point.Y });

    public void SendKey(int key, bool isDown)
        => Send(InputEventType, new JsonObject { ["kind"] = "key", ["key"] = key, ["down"] = isDown });

    public void SendButton(string button, bool isDown)
        => Send(InputEventType, new JsonObject { ["kind"] = "button", ["button"] = button, ["down"] = isDown });

    public void SendWheel(int delta) => Send(InputEventType, new JsonObject { ["kind"] = "wheel", ["delta"] = delta });

    public void SendPointer(PointF point)
        => Send(InputEventType, new JsonObject { ["kind"] = "pointer", ["x"] = point.X, ["y"] = point.Y });

    // One key of the typing count, never which one.
    public void SendTyped() => Send(TypedType, new JsonObject());

    public void ResetInput() => Send(InputResetType, new JsonObject());

    // Only the pose: nothing a Companion Session says reaches the page.
    public void SendPose(bool isTyping, CompanionMood? mood)
    {
        var payload = new JsonObject { ["typing"] = isTyping };
        if (mood is CompanionMood shown)
        {
            payload["mood"] = shown.ToString().ToLowerInvariant();
        }

        Send(CompanionPoseType, payload);
    }

    public void SendWandView(WandView view)
        => Send(WandViewType, new JsonObject
        {
            ["areaWidth"] = view.Area.Width,
            ["areaHeight"] = view.Area.Height,
            ["left"] = view.Window.Left,
            ["top"] = view.Window.Top,
            ["width"] = view.Window.Width,
            ["height"] = view.Window.Height,
            ["pointer"] = view.Pointer is PointF at ? new JsonObject { ["x"] = at.X, ["y"] = at.Y } : null
        });

    public void SendOpenActivity(string activity)
        => Send(OpenActivityType, new JsonObject { ["activity"] = activity });

    public void SendCloseActivity() => Send(CloseActivityType, new JsonObject());

    public void SendShield(bool isShielded)
        => Send(PrivacyChangedType, new JsonObject { ["shielded"] = isShielded });

    public void SendGameGuard(bool isOn, bool isCovered)
        => Send(GameGuardChangedType, new JsonObject { ["on"] = isOn, ["covered"] = isCovered });

    private void Handle(string type, JsonElement payload)
    {
        switch (type)
        {
            case DeskReadyType:
                SendSettings();
                PageReady?.Invoke();
                break;
            case HitTestResultType:
                ReadHit(payload);
                break;
            case CatPettedType:
                CatPetted?.Invoke();
                break;
            case MenuRequestedType:
                MenuRequested?.Invoke();
                break;
            case LoadProgressType:
                if (ReadSection(payload) is string loaded)
                {
                    SendProgress(loaded);
                    if (loaded == ActivityProgress.Fishing)
                    {
                        // The level first: the scene is built once the casts are known, and starts with a sound.
                        SendSound();
                        SendCasts();
                    }
                    else if (loaded is ActivityProgress.Cafe or ActivityProgress.Piano)
                    {
                        SendSound();
                    }
                }
                else
                {
                    Refuse(MalformedReason, type);
                }

                break;
            case SaveProgressType:
                SaveProgress(payload);
                break;
            case ActivityChangedType:
                ReadActivity(payload);
                break;
            case RequestResizeType:
                ReadResize(payload);
                break;
            case RequestPlaceType:
                ReadPlace(payload);
                break;
            case RequestKeyboardType:
                ReadKeyboard(payload);
                break;
            default:
                Refuse(UnknownTypeReason, type);
                break;
        }
    }

    private void ReadHit(JsonElement payload)
    {
        if ((payload.ValueKind == JsonValueKind.Object)
            && payload.TryGetProperty("id", out JsonElement id)
            && (id.ValueKind == JsonValueKind.Number)
            && id.TryGetInt32(out int question)
            && payload.TryGetProperty("zone", out JsonElement zone)
            && (zone.ValueKind == JsonValueKind.String)
            && (zone.ValueEquals(CatZone) || zone.ValueEquals(DeskZone) || zone.ValueEquals(NoZone)))
        {
            HitTested?.Invoke(question, !zone.ValueEquals(NoZone));
        }
        else
        {
            Refuse(MalformedReason, HitTestResultType);
        }
    }

    private void ReadActivity(JsonElement payload)
    {
        if ((payload.ValueKind == JsonValueKind.Object)
            && payload.TryGetProperty("activity", out JsonElement activity)
            && (activity.ValueKind == JsonValueKind.String)
            && ActivityArbiter.All.Any(known => activity.ValueEquals(known.Id))
            && payload.TryGetProperty("open", out JsonElement open)
            && (open.ValueKind is JsonValueKind.True or JsonValueKind.False))
        {
            // The wand loads no section, whose answer is how the other activities learn the level.
            if (open.GetBoolean() && activity.ValueEquals(ActivityArbiter.Wand))
            {
                SendSound();
            }

            ActivityReported?.Invoke(activity.GetString()!, open.GetBoolean());
        }
        else
        {
            Refuse(MalformedReason, ActivityChangedType);
        }
    }

    private void ReadResize(JsonElement payload)
    {
        if ((payload.ValueKind == JsonValueKind.Object)
            && TryReadLength(payload, "width", out int width)
            && TryReadLength(payload, "height", out int height))
        {
            ResizeRequested?.Invoke(new Size(width, height));
        }
        else
        {
            Refuse(MalformedReason, RequestResizeType);
        }
    }

    private void ReadPlace(JsonElement payload)
    {
        if ((payload.ValueKind == JsonValueKind.Object)
            && TryReadNumber(payload, "x", out float x)
            && TryReadNumber(payload, "y", out float y))
        {
            PlaceRequested?.Invoke(new PointF(x, y));
        }
        else
        {
            Refuse(MalformedReason, RequestPlaceType);
        }
    }

    private void ReadKeyboard(JsonElement payload)
    {
        if ((payload.ValueKind == JsonValueKind.Object)
            && payload.TryGetProperty("held", out JsonElement held)
            && (held.ValueKind is JsonValueKind.True or JsonValueKind.False))
        {
            KeyboardRequested?.Invoke(held.GetBoolean());
        }
        else
        {
            Refuse(MalformedReason, RequestKeyboardType);
        }
    }

    private static bool TryReadNumber(JsonElement payload, string name, out float number)
    {
        number = 0;
        return payload.TryGetProperty(name, out JsonElement value)
            && (value.ValueKind == JsonValueKind.Number)
            && value.TryGetSingle(out number)
            && float.IsFinite(number);
    }

    private static bool TryReadLength(JsonElement payload, string name, out int length)
    {
        length = 0;
        return payload.TryGetProperty(name, out JsonElement value)
            && (value.ValueKind == JsonValueKind.Number)
            && value.TryGetInt32(out length)
            && (length > 0);
    }

    private void SaveProgress(JsonElement payload)
    {
        if ((ReadSection(payload) is string section)
            && payload.TryGetProperty("revision", out JsonElement revision)
            && (revision.ValueKind == JsonValueKind.Number)
            && revision.TryGetInt64(out long baseRevision)
            && payload.TryGetProperty("data", out JsonElement data)
            && (data.ValueKind == JsonValueKind.Object))
        {
            bool isSaved = _activities.TrySave(section, baseRevision, JsonObject.Create(data)!, out ProgressSection current);
            JsonObject result = Describe(section, current);
            result["saved"] = isSaved;
            Send(SaveResultType, result);
        }
        else
        {
            Refuse(MalformedReason, SaveProgressType);
        }
    }

    private static string? ReadSection(JsonElement payload)
    {
        return (payload.ValueKind == JsonValueKind.Object)
            && payload.TryGetProperty("section", out JsonElement section)
            && (section.ValueKind == JsonValueKind.String)
            && ActivityProgress.HasSection(section.GetString()!)
            ? section.GetString()
            : null;
    }

    private void SendProgress(string section)
        => Send(ProgressSectionType, Describe(section, _activities.Read(section)));

    private void SendCasts()
        => Send(CastsChangedType, new JsonObject { ["earned"] = _activities.CastsEarned });

    // The effects channel, for the sounds an activity makes in the page.
    private void SendSound()
        => Send(SoundChangedType, new JsonObject { ["effects"] = _settings.Current.EffectsSound.Gain });

    private static JsonObject Describe(string name, ProgressSection section)
        => new() { ["section"] = name, ["revision"] = section.Revision, ["data"] = section.Data };

    private static (string? Type, bool IsKnownVersion, JsonElement Payload) ReadEnvelope(string json)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement message = document.RootElement;
            if ((message.ValueKind != JsonValueKind.Object)
                || !message.TryGetProperty("type", out JsonElement type)
                || (type.ValueKind != JsonValueKind.String))
            {
                return (null, false, default);
            }

            bool isKnownVersion = message.TryGetProperty("version", out JsonElement version)
                && (version.ValueKind == JsonValueKind.Number)
                && version.TryGetInt32(out int number)
                && (number == ProtocolVersion);
            // Cloned, to outlive the document.
            JsonElement payload = message.TryGetProperty("payload", out JsonElement found) ? found.Clone() : default;
            return (type.GetString(), isKnownVersion, payload);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // The second is text holding half of a surrogate pair, which parses but cannot be read.
            return (null, false, default);
        }
    }

    private void OnSettingsChanged(PetSettings previous, PetSettings current)
    {
        if ((current.SkinId != previous.SkinId) || (current.DeskLayout != previous.DeskLayout)
            || !current.Outfits.Equals(previous.Outfits) || (current.Knitting != previous.Knitting))
        {
            SendSettings();
        }

        if (current.EffectsSound != previous.EffectsSound)
        {
            SendSound();
        }
    }

    private void OnUnlocksChanged(IReadOnlyList<WardrobeItem> earned) => SendSettings();

    public void SendSettings()
    {
        PetSkin skin = _skin();
        var payload = new JsonObject { ["skin"] = Describe(skin) };
        Outfit worn = WardrobeCatalog.Worn(skin.Id, _settings.Current.Outfits.For(skin.Id), _activities);
        if (worn != new Outfit())
        {
            payload["outfit"] = Describe(worn);
        }

        DeskLayout layout = _settings.Current.DeskLayout;
        if (layout != DeskLayout.Compact65)
        {
            payload["keyboard"] = KeyboardId(layout);
        }

        if (_settings.Current.Knitting)
        {
            payload["knitting"] = true;
        }

        Send(SettingsSyncType, payload);
    }

    // The names the page of the stage has for the layouts other than its own default.
    private static string KeyboardId(DeskLayout layout) => layout switch
    {
        DeskLayout.Full98 => "98",
        DeskLayout.Full108 => "108",
        _ => "macbook"
    };

    private static JsonObject Describe(Outfit outfit)
    {
        var description = new JsonObject();
        foreach (WardrobeSlot slot in Enum.GetValues<WardrobeSlot>())
        {
            if (outfit[slot] is string item)
            {
                description[slot.ToString().ToLowerInvariant()] = item;
            }
        }

        return description;
    }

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
