using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

public static class CompanionEventMap
{
    // "manual" is for events sent by hand.
    private static readonly Dictionary<string, Dictionary<string, CompanionState>> Sources = new()
    {
        ["manual"] = new()
        {
            ["thinking"] = CompanionState.Thinking,
            ["coding"] = CompanionState.Coding,
            ["waiting-approval"] = CompanionState.WaitingApproval,
            ["done"] = CompanionState.Done,
            ["error"] = CompanionState.Error,
            ["end"] = CompanionState.Ended
        }
    };

    public static CompanionState? StateFor(string source, string eventName)
    {
        return Sources.TryGetValue(source, out Dictionary<string, CompanionState>? events)
            && events.TryGetValue(eventName, out CompanionState state)
            ? state
            : null;
    }
}
