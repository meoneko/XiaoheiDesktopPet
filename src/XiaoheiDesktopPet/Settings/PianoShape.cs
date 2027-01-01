using System.Text.Json;
using System.Text.Json.Nodes;

namespace XiaoheiDesktopPet.Settings;

// The piano section as the page saves it. Exactly these properties, so nothing else is kept for the page.
internal static class PianoShape
{
    private static readonly string[] Modes = { "type", "free", "listen" };

    private static readonly string[] Pieces =
    {
        "fur-elise", "canon-d", "minuet-g", "moonlight", "clair-de-lune", "gymnopedie-1", "chopin-nocturne-op9-2",
        "liebestraum-3", "bach-prelude-c", "hungarian-rhapsody-2", "turkish-march", "la-campanella",
        "fantaisie-impromptu", "mountain-king", "the-entertainer", "sugar-plum-fairy", "hungarian-dance-5",
        "minute-waltz"
    };

    public static bool Matches(JsonObject data)
    {
        return (data.Count == 3)
            && IsOneOf(data["mode"], Modes)
            && IsOneOf(data["piece"], Pieces)
            && (data["plays"] is JsonObject plays)
            && plays.All(entry => Pieces.Contains(entry.Key) && IsCount(entry.Value));
    }

    private static bool IsCount(JsonNode? node)
        => (node?.GetValueKind() == JsonValueKind.Number) && node.AsValue().TryGetValue(out long count) && (count >= 0);

    private static bool IsOneOf(JsonNode? node, string[] names)
        => (node?.GetValueKind() == JsonValueKind.String) && names.Contains(node.GetValue<string>());
}
