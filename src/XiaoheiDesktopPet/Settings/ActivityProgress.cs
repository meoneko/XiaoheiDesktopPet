using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace XiaoheiDesktopPet.Settings;

// The Progress Store sections that the page of the Desk Stage writes, and the wardrobe items they earn.
public sealed class ActivityProgress
{
    public const string Knitting = "knitting";
    public const string Fishing = "fishing";
    public const string Cafe = "cafe";
    public const string Piano = "piano";
    public const string HatSecondsProperty = "hatSeconds";
    public const string ScarfSecondsProperty = "scarfSeconds";
    // An hour and a half for each item.
    public const int KnittingSecondsPerItem = 5400;
    private const int MaxSectionBytes = 64 * 1024;

    private static readonly Dictionary<string, Func<JsonObject, bool>> Shapes = new()
    {
        [Knitting] = data => IsKnittingTime(data[HatSecondsProperty]) && IsKnittingTime(data[ScarfSecondsProperty]),
        [Fishing] = FishingShape.Matches,
        [Cafe] = CafeShape.Matches,
        [Piano] = PianoShape.Matches
    };

    private readonly ProgressStore _store;
    private readonly TypingProgress? _typing;

    // The items just earned; none when items were locked again.
    public event Action<IReadOnlyList<WardrobeItem>>? UnlocksChanged;

    // The name of a section that changed without the page asking for it.
    public event Action<string>? Cleared;

    public ActivityProgress(ProgressStore store, TypingProgress? typing = null)
    {
        _store = store;
        _typing = typing;
        if (typing != null)
        {
            typing.CastsChanged += () => CastsChanged?.Invoke();
        }
    }

    // The fishing section says how many of these are spent.
    public long CastsEarned => _typing?.CastsEarned ?? TypingProgress.StartingCasts;

    public event Action? CastsChanged;

    public static bool HasSection(string name) => Shapes.ContainsKey(name);

    public ProgressSection Read(string section) => _store.Read(section);

    public bool TrySave(string section, long baseRevision, JsonObject data, out ProgressSection current)
    {
        if (!Shapes.TryGetValue(section, out Func<JsonObject, bool>? hasShape)
            || (Encoding.UTF8.GetByteCount(data.ToJsonString()) > MaxSectionBytes)
            || !hasShape(data))
        {
            current = _store.Read(section);
            return false;
        }

        WardrobeItem[] before = EarnedItems();
        bool isSaved = _store.TrySave(section, baseRevision, data, out current);
        WardrobeItem[] earned = EarnedItems().Except(before).ToArray();
        if (earned.Length > 0)
        {
            UnlocksChanged?.Invoke(earned);
        }

        return isSaved;
    }

    public void Clear()
    {
        // With the record of the spent casts gone, the earned ones would come back as unspent.
        _typing?.ResetCasts();
        foreach (string section in Shapes.Keys)
        {
            _store.TrySave(section, _store.Read(section).Revision, new JsonObject(), out _);
            Cleared?.Invoke(section);
        }

        UnlocksChanged?.Invoke(Array.Empty<WardrobeItem>());
    }

    public bool HasEarned(WardrobeItem item) => item.EarnedBy switch
    {
        EarnedBy.KnittingHat => HasKnitted(HatSecondsProperty),
        EarnedBy.KnittingScarf => HasKnitted(ScarfSecondsProperty),
        EarnedBy.FishingGoldCrown => HasCaught(FishingShape.GoldCrown),
        EarnedBy.FishingDiamondCrown => HasCaught(FishingShape.DiamondCrown),
        _ => false
    };

    private WardrobeItem[] EarnedItems() => WardrobeCatalog.Items.Where(HasEarned).ToArray();

    // The file can be edited by hand, so anything but a number counts as none.
    private bool HasKnitted(string property)
        => IsKnittingTime(_store.Read(Knitting).Data[property], out double seconds) && (seconds >= KnittingSecondsPerItem);

    private bool HasCaught(string catchId)
        => (_store.Read(Fishing).Data[FishingShape.CatchesProperty] is JsonObject catches)
            && (ProgressStore.ReadCount(catches[catchId]) > 0);

    private static bool IsKnittingTime(JsonNode? node) => IsKnittingTime(node, out _);

    private static bool IsKnittingTime(JsonNode? node, out double seconds)
    {
        seconds = 0;
        return (node?.GetValueKind() == JsonValueKind.Number)
            && node.AsValue().TryGetValue(out seconds)
            && (seconds is >= 0 and <= KnittingSecondsPerItem);
    }
}
