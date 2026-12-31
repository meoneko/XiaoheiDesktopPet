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

    // The catches that swim in the tank, whose duplicates can become treats.
    private static readonly string[] TankIds =
    {
        "puffer", "salmon", "turtle", "koi", "octopus", "lobster", "crab",
        "arowana", "manta", "narwhal", "angler", "oarfish"
    };

    private static readonly string[] Treats = { "chicken", "salmon", "lobster" };
    private static readonly string[] Rules = { "focus", "casual" };
    private static readonly string[] Players = { "companion", "manual" };

    public static bool Matches(JsonObject data)
    {
        return (data.Count == 7)
            && IsCount(data["spent"])
            && IsOneOf(data["rule"], Rules)
            && IsOneOf(data["play"], Players)
            && IsCount(data["lucky"]) && (ProgressStore.ReadCount(data["lucky"]) <= MaxLuckyCasts)
            && (data["treats"] is JsonObject treats) && (treats.Count == Treats.Length)
            && Treats.All(treat => IsCount(treats[treat]))
            && (data[CatchesProperty] is JsonObject catches)
            && catches.All(entry => CatchIds.Contains(entry.Key) && IsCount(entry.Value))
            && (data["traded"] is JsonObject traded)
            && traded.All(entry => IsDuplicates(entry.Key, entry.Value, catches));
    }

    // One fish of each species stays in the tank, so fewer can be traded than were caught.
    private static bool IsDuplicates(string catchId, JsonNode? traded, JsonObject catches)
        => TankIds.Contains(catchId) && IsCount(traded)
            && (ProgressStore.ReadCount(traded) < ProgressStore.ReadCount(catches[catchId]));

    private static bool IsCount(JsonNode? node)
        => (node?.GetValueKind() == JsonValueKind.Number) && node.AsValue().TryGetValue(out long count) && (count >= 0);

    private static bool IsOneOf(JsonNode? node, string[] names)
        => (node?.GetValueKind() == JsonValueKind.String) && names.Contains(node.GetValue<string>());
}
