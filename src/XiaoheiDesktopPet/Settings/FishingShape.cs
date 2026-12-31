using System.Text.Json;
using System.Text.Json.Nodes;

namespace XiaoheiDesktopPet.Settings;

// The fishing section as the page saves it. Exactly these properties, so nothing else is kept for the page.
internal static class FishingShape
{
    public const string CatchesProperty = "catches";
    public const string GoldCrown = "crown";
    public const string DiamondCrown = "diamond_crown";
    private const int MaxLuckyCasts = 3;

    // The solo catches of upstream; the ids of online co-op catches are refused.
    private static readonly string[] CatchIds =
    {
        "drumstick", "puffer", "salmon", "turtle", "koi", "octopus", "lobster", "crab", GoldCrown, DiamondCrown,
        "arowana", "manta", "narwhal", "angler", "oarfish"
    };

    private static readonly string[] Treats = { "chicken", "salmon", "lobster" };
    private static readonly string[] Rules = { "focus", "casual" };
    private static readonly string[] Players = { "companion", "manual" };

    public static bool Matches(JsonObject data)
    {
        return (data.Count == 6)
            && IsCount(data["spent"])
            && IsOneOf(data["rule"], Rules)
            && IsOneOf(data["play"], Players)
            && IsCount(data["lucky"]) && (ProgressStore.ReadCount(data["lucky"]) <= MaxLuckyCasts)
            && (data["treats"] is JsonObject treats) && (treats.Count == Treats.Length)
            && Treats.All(treat => IsCount(treats[treat]))
            && (data[CatchesProperty] is JsonObject catches)
            && catches.All(entry => CatchIds.Contains(entry.Key) && IsCount(entry.Value));
    }

    private static bool IsCount(JsonNode? node)
        => (node?.GetValueKind() == JsonValueKind.Number) && node.AsValue().TryGetValue(out long count) && (count >= 0);

    private static bool IsOneOf(JsonNode? node, string[] names)
        => (node?.GetValueKind() == JsonValueKind.String) && names.Contains(node.GetValue<string>());
}
