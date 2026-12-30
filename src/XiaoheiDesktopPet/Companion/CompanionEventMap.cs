using XiaoheiDesktopPet.Connectors;

namespace XiaoheiDesktopPet.Companion;

public static class CompanionEventMap
{
    public const string ToolStart = "PreToolUse";

    // Names the Antigravity relay makes up for what its payloads say without naming.
    public const string Working = "Working";
    public const string Finished = "Stop";
    public const string Failed = "StopFailure";
    public const string Leave = "Leave";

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
        },
        ["claude-code"] = new()
        {
            ["UserPromptSubmit"] = CompanionState.Thinking,
            ["PermissionDenied"] = CompanionState.Thinking,
            [ToolStart] = CompanionState.Coding,
            ["PostToolUse"] = CompanionState.Coding,
            ["PostToolUseFailure"] = CompanionState.Coding,
            ["PermissionRequest"] = CompanionState.WaitingApproval,
            ["Stop"] = CompanionState.Done,
            ["StopFailure"] = CompanionState.Error,
            ["Interrupt"] = CompanionState.Ended,
            ["SessionEnd"] = CompanionState.Ended
        },
        [AntigravityPayload.Source] = new()
        {
            ["PreInvocation"] = CompanionState.Thinking,
            ["PostToolUse"] = CompanionState.Coding,
            [Working] = CompanionState.Coding,
            [Finished] = CompanionState.Done,
            [Failed] = CompanionState.Error,
            [Leave] = CompanionState.Ended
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
