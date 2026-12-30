using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace XiaoheiDesktopPet.Connectors;

// The {"hooks": {event: [{"hooks": [hook]}]}} layout of a config. Only hooks the caller calls its own are
// ever changed or removed.
internal sealed class CommandHooks
{
    private const string HooksName = "hooks";
    private const string CommandName = "command";

    private readonly Func<JsonElement, bool> _isOwn;

    public CommandHooks(Func<JsonElement, bool> isOwn)
    {
        _isOwn = isOwn;
    }

    public IReadOnlyList<(string Event, string Command)> Own(byte[] content)
    {
        JsonText text = JsonText.Parse(content);
        return Find(text)
            .Select(found => (found.Event.Name, text.Value(found.Hook).GetProperty(CommandName).GetString() ?? string.Empty))
            .ToList();
    }

    // Returns the same array when there is nothing to do.
    public byte[] Add(byte[] content, IEnumerable<string> events, string command, Func<JsonObject> newHook)
    {
        while (MovedHook(JsonText.Parse(content), command) is (JsonText text, JsonSpan old))
        {
            content = text.Replace(old, JsonValue.Create(command));
        }

        foreach (string name in events)
        {
            content = AddTo(content, name, newHook);
        }

        return content;
    }

    // "before" is the file as it was without our hooks: what it already had empty stays, empty again.
    public byte[] Remove(byte[] content, byte[]? before)
    {
        JsonSpan? hooksBefore = before == null ? null : HooksOf(JsonText.Parse(before));
        while (true)
        {
            JsonText text = JsonText.Parse(content);
            if (Find(text).FirstOrDefault() is not { Hook: not null } found)
            {
                return content;
            }

            content = Cut(text, found, hooksBefore);
        }
    }

    // Whatever only our hook kept from being empty goes with it.
    private static byte[] Cut(JsonText text, Found found, JsonSpan? hooksBefore)
    {
        bool isGroupOurs = found.Group.Items.All(member => member.Name is HooksName or "matcher");
        if ((found.List.Items.Count > 1) || !isGroupOurs)
        {
            return text.Remove(found.List, found.List.Items.IndexOf(found.Hook));
        }

        if ((found.Event.Items.Count > 1) || (hooksBefore?.Member(found.Event.Name) != null))
        {
            return text.Remove(found.Event, found.Event.Items.IndexOf(found.Group));
        }

        return (found.Hooks.Items.Count > 1) || (hooksBefore != null)
            ? text.Remove(found.Hooks, found.Hooks.Items.IndexOf(found.Event))
            : text.Remove(text.Root, text.Root.MemberIndex(HooksName));
    }

    private (JsonText, JsonSpan)? MovedHook(JsonText text, string command)
    {
        foreach (Found found in Find(text))
        {
            if ((found.Hook.Member(CommandName) is JsonSpan written)
                && !IsSamePath(text.Value(written).GetString() ?? string.Empty, command))
            {
                return (text, written);
            }
        }

        return null;
    }

    public static bool IsSamePath(string one, string other)
        => string.Equals(Path.GetFullPath(one), Path.GetFullPath(other), StringComparison.OrdinalIgnoreCase);

    private byte[] AddTo(byte[] content, string name, Func<JsonObject> newHook)
    {
        JsonText text = JsonText.Parse(content);
        if (HooksOf(text) is not JsonSpan hooks)
        {
            return AddTo(text.Append(text.Root, HooksName, new JsonObject()), name, newHook);
        }

        if (hooks.Member(name) is not JsonSpan groups)
        {
            return AddTo(text.Append(hooks, name, new JsonArray()), name, newHook);
        }

        Require(groups, JsonValueKind.Array);
        if (Find(text).Any(found => found.Event == groups))
        {
            return content;
        }

        return text.Append(groups, null, new JsonObject { [HooksName] = new JsonArray(newHook()) });
    }

    private static JsonSpan? HooksOf(JsonText text)
    {
        Require(text.Root, JsonValueKind.Object);
        JsonSpan? hooks = text.Root.Member(HooksName);
        if (hooks != null)
        {
            Require(hooks, JsonValueKind.Object);
        }

        return hooks;
    }

    internal static void Require(JsonSpan span, JsonValueKind kind)
    {
        if (span.Kind != kind)
        {
            throw new InvalidDataException($"Expected {kind} and found {span.Kind}.");
        }
    }

    private IEnumerable<Found> Find(JsonText text)
    {
        if (HooksOf(text) is not JsonSpan hooks)
        {
            yield break;
        }

        foreach (JsonSpan groups in hooks.Items)
        {
            // Throws for an event named twice.
            hooks.MemberIndex(groups.Name);
            if (groups.Kind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (JsonSpan group in groups.Items)
            {
                if ((group.Kind != JsonValueKind.Object)
                    || (group.Member(HooksName) is not { Kind: JsonValueKind.Array } list))
                {
                    continue;
                }

                foreach (JsonSpan hook in list.Items)
                {
                    if (IsOwn(text, hook))
                    {
                        yield return new Found(hooks, groups, group, list, hook);
                    }
                }
            }
        }
    }

    private bool IsOwn(JsonText text, JsonSpan hook)
    {
        try
        {
            return (hook.Kind == JsonValueKind.Object) && _isOwn(text.Value(hook));
        }
        catch (InvalidOperationException)
        {
            // A string holding half of a surrogate pair, which nothing of ours does.
            return false;
        }
    }

    private sealed record Found(JsonSpan Hooks, JsonSpan Event, JsonSpan Group, JsonSpan List, JsonSpan Hook);
}
