using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.UI;

// What a row says that only its own tool can.
public sealed record ConnectorTexts(
    string Title,
    string NotFound,
    string Reports,
    string HooksDisabled,
    Func<ConfigOutcome, string> Problem,
    Func<ConfigOutcome, string> Refused,
    // Asked only once the tool has been found.
    Func<ConnectorSnapshot, IEnumerable<string>> Notes)
{
    public static ConnectorTexts For(ToolConnector connector)
        => connector is AntigravityConnector ? AntigravityLabels.Texts : ConnectorLabels.ClaudeCode;
}
