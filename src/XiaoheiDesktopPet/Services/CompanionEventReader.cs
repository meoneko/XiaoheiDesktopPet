using System.Text.Json;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

public static class CompanionEventReader
{
    public const int MaxSessionIdLength = 128;
    public const int MaxProjectLength = 64;

    // False when the body is not an event. A name no table maps yet gives true and no event.
    public static bool TryRead(ReadOnlyMemory<byte> body, out CompanionEvent? received)
    {
        received = null;
        try
        {
            using JsonDocument document = JsonDocument.Parse(body);
            JsonElement root = document.RootElement;
            if ((root.ValueKind != JsonValueKind.Object)
                || !TryText(root, "source", out string source)
                || !TryText(root, "sessionId", out string sessionId)
                || !TryText(root, "event", out string eventName))
            {
                return false;
            }

            sessionId = CompanionText.Clean(sessionId, MaxSessionIdLength);
            string project = string.Empty;
            if (root.TryGetProperty("project", out JsonElement folder) && (folder.ValueKind != JsonValueKind.Null))
            {
                if (!TryText(root, "project", out project))
                {
                    return false;
                }

                project = CompanionText.FolderName(project, MaxProjectLength);
            }

            if (sessionId.Length == 0)
            {
                return false;
            }

            if (CompanionEventMap.StateFor(source, eventName) is CompanionState state)
            {
                bool isToolStart = eventName == CompanionEventMap.ToolStart;
                received = new CompanionEvent(source, sessionId, state, project, isToolStart);
            }

            return true;
        }
        // InvalidOperationException is text that is not UTF-8 or holds half of a surrogate pair.
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    public static bool TryText(JsonElement root, string property, out string text)
    {
        bool isText = root.TryGetProperty(property, out JsonElement value) && (value.ValueKind == JsonValueKind.String);
        text = isText ? value.GetString() ?? string.Empty : string.Empty;
        return isText;
    }
}
