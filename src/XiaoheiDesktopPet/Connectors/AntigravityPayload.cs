using System.Text.Json;
using XiaoheiDesktopPet.Companion;

namespace XiaoheiDesktopPet.Connectors;

public static class AntigravityPayload
{
    public const string Source = "antigravity";
    public const string EventOption = "--event";
    // As documented, an empty answer object on these approves and denies nothing. PreToolUse can, so it must
    // never be listed here.
    public static readonly IReadOnlyList<string> Events = new[] { PreInvocation, PostToolUse, Stop };

    private const string PreInvocation = "PreInvocation";
    private const string PostToolUse = "PostToolUse";
    private const string Stop = "Stop";

    // False for an event we do not install on, which gets no answer and sends nothing.
    public static bool TryRead(JsonElement root, string eventName, out RelayedHook? hook)
    {
        hook = null;
        bool isNamed = CompanionEventReader.TryText(root, "hookEventName", out string named);
        if (!Events.Contains(eventName) || (isNamed && (named != eventName)))
        {
            return false;
        }

        CompanionEventReader.TryText(root, "conversationId", out string conversation);
        CompanionEventReader.TryText(root, "rootConversationId", out string top);
        bool isSubagent = (top.Length > 0) && (conversation.Length > 0) && (top != conversation);
        string session = top.Length > 0 ? top : conversation;
        // A subagent's loop ending says nothing about the turn the user is waiting for.
        if ((session.Length > 0) && !(isSubagent && (eventName == Stop)))
        {
            // A subagent's folder would rename the badge; an empty one leaves the name it has.
            string folder = isSubagent ? string.Empty : Folder(root);
            hook = new RelayedHook(session, Relayed(root, eventName, isSubagent), folder);
        }

        return true;
    }

    // A name of the pet's own: the reason and the error text go no further.
    private static string Relayed(JsonElement root, string eventName, bool isSubagent)
    {
        if (eventName == Stop)
        {
            return Ending(root);
        }

        // Later model calls of a turn follow its tools, so the turn is still at work.
        bool isAtWork = isSubagent || ((eventName == PreInvocation) && IsLaterCall(root));
        return isAtWork ? CompanionEventMap.Working : eventName;
    }

    private static bool IsLaterCall(JsonElement root)
        => root.TryGetProperty("invocationNum", out JsonElement number)
            && (number.ValueKind == JsonValueKind.Number)
            && number.TryGetInt32(out int call)
            && (call > 0);

    private static string Ending(JsonElement root)
    {
        CompanionEventReader.TryText(root, "terminationReason", out string reason);
        reason = reason.ToUpperInvariant();
        if (reason is "USER_CANCELED" or "USER_CANCELLED")
        {
            return CompanionEventMap.Leave;
        }

        if (HasError(root))
        {
            return CompanionEventMap.Failed;
        }

        // False while background commands still run, which per the docs means the agent is not finished.
        bool isBusy = root.TryGetProperty("fullyIdle", out JsonElement idle) && (idle.ValueKind == JsonValueKind.False);
        return reason switch
        {
            "ERROR" or "MAX_INVOCATIONS" or "MAX_FORCED_INVOCATIONS" or "MAX_TOKEN_BUDGET_EXCEEDED"
                or "MAX_STEPS_EXCEEDED" => CompanionEventMap.Failed,
            "NO_TOOL_CALL" or "TERMINAL_STEP_TYPE" or "TERMINAL_CUSTOM_HOOK" or "INJECTED_RESPONSE" or "MODEL_STOP"
                => isBusy ? CompanionEventMap.Working : CompanionEventMap.Finished,
            // A reason from a later version claims neither success nor failure.
            _ => CompanionEventMap.Leave
        };
    }

    private static bool HasError(JsonElement root)
        => root.TryGetProperty("error", out JsonElement error)
            && (error.ValueKind != JsonValueKind.Null)
            && !((error.ValueKind == JsonValueKind.String) && string.IsNullOrWhiteSpace(error.GetString()));

    private static string Folder(JsonElement root)
    {
        if (root.TryGetProperty("workspacePaths", out JsonElement paths) && (paths.ValueKind == JsonValueKind.Array))
        {
            foreach (JsonElement path in paths.EnumerateArray())
            {
                if ((path.ValueKind == JsonValueKind.String) && (path.GetString() is { Length: > 0 } folder))
                {
                    return folder;
                }
            }
        }

        CompanionEventReader.TryText(root, "cwd", out string directory);
        return directory;
    }
}
