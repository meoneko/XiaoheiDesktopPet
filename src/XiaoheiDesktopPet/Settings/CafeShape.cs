using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace XiaoheiDesktopPet.Settings;

// The cat café section as the page saves it. Exactly these properties, so nothing else is kept for the page.
internal static class CafeShape
{
    // The log of the day keeps this many cups and no more.
    private const int LogLength = 24;
    private const int TraySlots = 3;
    private const string RandomDrink = "auto";

    private static readonly string[] DrinkIds =
    {
        "paw_latte", "strawberry_cloud", "kuro_matcha", "morning_iced", "caramel_cocoa", "osmanthus_oat",
        "sea_salt_cold", "peach_fizz", "coconut_latte", "tiramisu_mocha", "boba_milk", "midnight_special"
    };

    private static readonly string[] Ambiences = { "off", "rain", "purr", "fire" };

    public static bool Matches(JsonObject data)
    {
        return (data.Count == 8)
            && IsTime(data["date"], "yyyy-MM-dd")
            && IsCount(data["today"])
            && IsCount(data["total"])
            && (data["drinks"] is JsonObject drinks)
            && drinks.All(entry => DrinkIds.Contains(entry.Key) && IsCount(entry.Value))
            && (data["log"] is JsonArray log) && (log.Count <= LogLength) && log.All(IsServed)
            && (data["tray"] is JsonArray tray) && (tray.Count == TraySlots)
            && tray.All(cup => (cup == null) || IsOneOf(cup, DrinkIds))
            && (IsOneOf(data["choice"], DrinkIds) || IsOneOf(data["choice"], new[] { RandomDrink }))
            && IsOneOf(data["ambient"], Ambiences);
    }

    private static bool IsServed(JsonNode? node)
        => (node is JsonObject served) && (served.Count == 2)
            && IsOneOf(served["drinkId"], DrinkIds) && IsTime(served["time"], "HH:mm");

    private static bool IsCount(JsonNode? node)
        => (node?.GetValueKind() == JsonValueKind.Number) && node.AsValue().TryGetValue(out long count) && (count >= 0);

    private static bool IsOneOf(JsonNode? node, string[] names)
        => (node?.GetValueKind() == JsonValueKind.String) && names.Contains(node.GetValue<string>());

    private static bool IsTime(JsonNode? node, string format)
        => (node?.GetValueKind() == JsonValueKind.String)
            && DateTime.TryParseExact(
                node.GetValue<string>(), format, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}
