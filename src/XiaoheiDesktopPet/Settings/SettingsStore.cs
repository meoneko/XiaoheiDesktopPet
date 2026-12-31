using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Audio;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Input;
using XiaoheiDesktopPet.Platform;

namespace XiaoheiDesktopPet.Settings;

public sealed class SettingsStore : IDisposable
{
    private const int SchemaVersion = 1;
    private const string FileName = "settings.json";
    // The single mute of earlier versions, which covered typing and effects.
    private const string LegacyMutedKey = "Muted";
    private const string TypingKey = "Typing";
    private const string EffectsKey = "Effects";
    private const string AlertKey = "Alert";
    private const string VolumeSuffix = "Volume";
    private const string MutedSuffix = "Muted";

    private readonly PortableJsonFile _file;

    public string DataRoot { get; }
    public FileLoadOutcome LoadOutcome { get; }
    public PetSettings Current { get; private set; }

    public event Action<PetSettings, PetSettings>? Changed;

    public SettingsStore(string dataRoot, IDebounceScheduler scheduler)
    {
        DataRoot = dataRoot;
        _file = new PortableJsonFile(Path.Combine(dataRoot, FileName), SchemaVersion, scheduler);
        LoadOutcome = _file.Load(out JsonObject? document);
        Current = document == null ? new PetSettings() : FromDocument(document);
    }

    public void Update(Func<PetSettings, PetSettings> change)
    {
        PetSettings previous = Current;
        PetSettings next = Normalize(change(previous));
        if (next == previous)
        {
            return;
        }

        Current = next;
        _file.Save(ToDocument(next));
        Changed?.Invoke(previous, next);
    }

    public bool TrySaveNow() => _file.TryFlush();

    public void Dispose() => _file.Dispose();

    private static PetSettings Normalize(PetSettings settings) => settings with
    {
        SkinId = string.IsNullOrWhiteSpace(settings.SkinId) ? PetSettings.DefaultSkinId : settings.SkinId,
        MiniCount = Math.Clamp(settings.MiniCount, PetSettings.MinMiniCount, PetSettings.MaxMiniCount),
        DeskZoom = Math.Clamp(settings.DeskZoom, DeskPlacement.MinZoom, DeskPlacement.MaxZoom),
        CompanionPort = PetSettings.IsCompanionPort(settings.CompanionPort)
            ? settings.CompanionPort
            : PetSettings.DefaultCompanionPort,
        TypingSound = Normalize(settings.TypingSound),
        EffectsSound = Normalize(settings.EffectsSound),
        AlertSound = Normalize(settings.AlertSound)
    };

    private static SoundLevel Normalize(SoundLevel level)
        => level with { Volume = Math.Clamp(level.Volume, 0, SoundLevel.MaxVolume) };

    private static JsonObject ToDocument(PetSettings settings)
    {
        var document = new JsonObject
        {
            [Key(nameof(PetSettings.SkinId))] = settings.SkinId,
            [Key(nameof(PetSettings.MiniCount))] = settings.MiniCount,
            [Key(nameof(PetSettings.SoundTheme))] = settings.SoundTheme.ToString(),
            [Key(nameof(PetSettings.KeyboardReaction))] = settings.KeyboardReaction,
            [Key(nameof(PetSettings.MenuStyle))] = settings.MenuStyle.ToString(),
            [Key(nameof(PetSettings.StageMode))] = settings.StageMode.ToString(),
            [Key(nameof(PetSettings.SpanAllScreens))] = settings.SpanAllScreens,
            [Key(nameof(PetSettings.WalkInsideTaskbar))] = settings.WalkInsideTaskbar,
            [Key(nameof(PetSettings.ManualShield))] = settings.ManualShield,
            [Key(nameof(PetSettings.GameGuard))] = settings.GameGuard,
            [Key(nameof(PetSettings.AntiCheatSafeMode))] = settings.AntiCheatSafeMode,
            [Key(nameof(PetSettings.CompanionServer))] = settings.CompanionServer,
            [Key(nameof(PetSettings.CompanionPort))] = settings.CompanionPort,
            [Key(nameof(PetSettings.CompanionFinishedChime))] = settings.CompanionFinishedChime,
            [Key(nameof(PetSettings.TerminalApps))] = ToArray(settings.TerminalApps),
            [Key(nameof(PetSettings.ProtectedApps))] = ToArray(settings.ProtectedApps),
            [Key(nameof(PetSettings.PasswordStyleOnlyApps))] = ToArray(settings.PasswordStyleOnlyApps)
        };
        document[Key(nameof(PetSettings.DeskLocked))] = settings.DeskLocked;
        document[Key(nameof(PetSettings.Knitting))] = settings.Knitting;
        document[Key(nameof(PetSettings.DeskZoom))] = settings.DeskZoom;
        document[Key(nameof(PetSettings.DeskLayout))] = settings.DeskLayout.ToString();
        document[Key(nameof(PetSettings.Outfits))] = ToObject(settings.Outfits);
        if (settings.DeskPlace is DeskPlace place)
        {
            document[Key(nameof(PetSettings.DeskPlace))] = ToObject(place);
        }

        WriteLevel(document, TypingKey, settings.TypingSound);
        WriteLevel(document, EffectsKey, settings.EffectsSound);
        WriteLevel(document, AlertKey, settings.AlertSound);
        return document;
    }

    private static void WriteLevel(JsonObject document, string channel, SoundLevel level)
    {
        document[Key(channel + VolumeSuffix)] = level.Volume;
        document[Key(channel + MutedSuffix)] = level.Muted;
    }

    private static SoundLevel ReadLevel(JsonObject document, string channel, bool mutedIfAbsent)
    {
        return new SoundLevel(
            Value(document, channel + VolumeSuffix, SoundLevel.MaxVolume),
            Value(document, channel + MutedSuffix, mutedIfAbsent));
    }

    private static PetSettings FromDocument(JsonObject document)
    {
        var defaults = new PetSettings();
        bool mutedBefore = Value(document, LegacyMutedKey, false);
        return Normalize(new PetSettings
        {
            SkinId = Value(document, nameof(PetSettings.SkinId), defaults.SkinId),
            MiniCount = Value(document, nameof(PetSettings.MiniCount), defaults.MiniCount),
            SoundTheme = EnumValue(document, nameof(PetSettings.SoundTheme), defaults.SoundTheme),
            TypingSound = ReadLevel(document, TypingKey, mutedBefore),
            EffectsSound = ReadLevel(document, EffectsKey, mutedBefore),
            AlertSound = ReadLevel(document, AlertKey, mutedIfAbsent: false),
            KeyboardReaction = Value(document, nameof(PetSettings.KeyboardReaction), defaults.KeyboardReaction),
            MenuStyle = EnumValue(document, nameof(PetSettings.MenuStyle), defaults.MenuStyle),
            DeskLocked = Value(document, nameof(PetSettings.DeskLocked), defaults.DeskLocked),
            Knitting = Value(document, nameof(PetSettings.Knitting), defaults.Knitting),
            DeskZoom = Value(document, nameof(PetSettings.DeskZoom), defaults.DeskZoom),
            DeskLayout = EnumValue(document, nameof(PetSettings.DeskLayout), defaults.DeskLayout),
            Outfits = ReadOutfits(document[Key(nameof(PetSettings.Outfits))] as JsonObject),
            DeskPlace = ReadPlace(document[Key(nameof(PetSettings.DeskPlace))] as JsonObject),
            StageMode = EnumValue(document, nameof(PetSettings.StageMode), defaults.StageMode),
            SpanAllScreens = Value(document, nameof(PetSettings.SpanAllScreens), defaults.SpanAllScreens),
            WalkInsideTaskbar = Value(document, nameof(PetSettings.WalkInsideTaskbar), defaults.WalkInsideTaskbar),
            ManualShield = Value(document, nameof(PetSettings.ManualShield), defaults.ManualShield),
            GameGuard = Value(document, nameof(PetSettings.GameGuard), defaults.GameGuard),
            AntiCheatSafeMode =
                Value(document, nameof(PetSettings.AntiCheatSafeMode), defaults.AntiCheatSafeMode),
            CompanionServer = Value(document, nameof(PetSettings.CompanionServer), defaults.CompanionServer),
            CompanionPort = Value(document, nameof(PetSettings.CompanionPort), defaults.CompanionPort),
            CompanionFinishedChime =
                Value(document, nameof(PetSettings.CompanionFinishedChime), defaults.CompanionFinishedChime),
            TerminalApps = Apps(document, nameof(PetSettings.TerminalApps), defaults.TerminalApps),
            ProtectedApps = Apps(document, nameof(PetSettings.ProtectedApps), defaults.ProtectedApps),
            PasswordStyleOnlyApps =
                Apps(document, nameof(PetSettings.PasswordStyleOnlyApps), defaults.PasswordStyleOnlyApps)
        });
    }

    private static JsonObject ToObject(DeskPlace place) => new()
    {
        [Key(nameof(DeskPlace.Monitor))] = place.Monitor,
        [Key(nameof(DeskPlace.Right))] = place.Right,
        [Key(nameof(DeskPlace.Bottom))] = place.Bottom
    };

    private static DeskPlace? ReadPlace(JsonObject? place)
    {
        if (place == null)
        {
            return null;
        }

        string monitor = Value(place, nameof(DeskPlace.Monitor), string.Empty);
        return new DeskPlace(
            monitor,
            Value(place, nameof(DeskPlace.Right), 0.0),
            Value(place, nameof(DeskPlace.Bottom), 0.0));
    }

    private static JsonObject ToObject(OutfitList outfits)
    {
        var document = new JsonObject();
        foreach ((string skinId, Outfit outfit) in outfits.BySkin)
        {
            var worn = new JsonObject();
            foreach (WardrobeSlot slot in Enum.GetValues<WardrobeSlot>())
            {
                if (outfit[slot] is string item)
                {
                    worn[Key(slot.ToString())] = item;
                }
            }

            document[skinId] = worn;
        }

        return document;
    }

    // Items this version does not know are kept, so that going back to a newer one finds them again.
    private static OutfitList ReadOutfits(JsonObject? document)
    {
        OutfitList outfits = OutfitList.Empty;
        foreach ((string skinId, JsonNode? node) in document ?? new JsonObject())
        {
            if (node is JsonObject worn)
            {
                Outfit outfit = Enum.GetValues<WardrobeSlot>().Aggregate(
                    new Outfit(),
                    (read, slot) => read.Wearing(slot, Read<string?>(worn[Key(slot.ToString())], null)));
                outfits = outfits.With(skinId, outfit);
            }
        }

        return outfits;
    }

    private static JsonArray ToArray(AppList apps)
        => new(apps.Names.Select(name => (JsonNode?)JsonValue.Create(name)).ToArray());

    // An emptied list stays empty; a list with nothing readable in it is damaged and falls back.
    private static AppList Apps(JsonObject document, string property, AppList fallback)
    {
        if (document[Key(property)] is not JsonArray array)
        {
            return fallback;
        }

        string[] names = array.Select(node => Read(node, string.Empty)).Where(name => name.Length > 0).ToArray();
        return (names.Length == 0) && (array.Count > 0) ? fallback : new AppList(names);
    }

    private static T Value<T>(JsonObject document, string property, T fallback) => Read(document[Key(property)], fallback);

    private static T Read<T>(JsonNode? node, T fallback)
    {
        try
        {
            return node is JsonValue entry && entry.TryGetValue(out T? value) && (value != null) ? value : fallback;
        }
        catch (InvalidOperationException)
        {
            // Text holding half of a surrogate pair parses but cannot be read.
            return fallback;
        }
    }

    private static TEnum EnumValue<TEnum>(JsonObject document, string property, TEnum fallback)
        where TEnum : struct, Enum
    {
        string name = Value(document, property, string.Empty);
        return Enum.TryParse(name, out TEnum value) && Enum.IsDefined(value) ? value : fallback;
    }

    private static string Key(string property) => JsonNamingPolicy.CamelCase.ConvertName(property);
}
