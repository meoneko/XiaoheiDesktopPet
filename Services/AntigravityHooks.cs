using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace XiaoheiDesktopPet.Services;

// The {name: {event: [hook]}} layout of hooks.json, where tool events wrap their hooks in a matcher. Only hooks
// the caller calls its own are ever changed or removed.
internal sealed class AntigravityHooks
{
    private const string HooksName = "hooks";
    private const string CommandName = "command";
    private const string TypeName = "type";
    private const string MatcherName = "matcher";
    private const string EnabledName = "enabled";

    // The event a command of ours reports, or null for anyone else's.
    private readonly Func<string, string?> _ownEvent;

    public AntigravityHooks(Func<string, string?> ownEvent)
    {
        _ownEvent = ownEvent;
    }

    public IReadOnlyList<(string Event, string Reports, string Command, bool IsEnabled)> Own(byte[] content)
        => Find(JsonText.Parse(content))
            .Select(found => (
                found.Event.Name,
                found.Reports,
                found.Command,
                found.Group.Member(EnabledName)?.Kind != JsonValueKind.False))
            .ToList();

    // Returns the same array when there is nothing to do.
    public byte[] Add(
        byte[] content,
        IReadOnlyList<string> events,
        string groupName,
        Func<string, JsonNode> newItem,
        Func<string, string, string?> movedCommand)
    {
        while (MovedHook(JsonText.Parse(content), movedCommand) is (JsonText text, JsonSpan old, string command))
        {
            content = text.Replace(old, JsonValue.Create(command));
        }

        while (true)
        {
            JsonText text = JsonText.Parse(content);
            Found[] own = Find(text).ToArray();
            string[] missing = events
                .Where(name => !own.Any(found => (found.Event.Name == name) && (found.Reports == name)))
                .ToArray();
            if (missing.Length == 0)
            {
                return content;
            }

            // Never a group that also holds someone else's hooks.
            JsonSpan? group = own.Select(found => found.Group).FirstOrDefault(found => IsOurs(text, found));
            if (group == null)
            {
                var added = new JsonObject();
                foreach (string name in missing)
                {
                    added[name] = new JsonArray(newItem(name));
                }

                return text.Append(text.Root, FreeName(text.Root, groupName), added);
            }

            if (group.Member(missing[0]) is not JsonSpan items)
            {
                content = text.Append(group, missing[0], new JsonArray(newItem(missing[0])));
                continue;
            }

            if (items.Kind != JsonValueKind.Array)
            {
                throw new InvalidDataException($"Expected an array and found {items.Kind}.");
            }

            content = text.Append(items, null, newItem(missing[0]));
        }
    }

    // "before" is the file as it was without our hooks: what it already had empty stays, empty again.
    public byte[] Remove(byte[] content, byte[]? before)
    {
        JsonSpan? rootBefore = before == null ? null : JsonText.Parse(before).Root;
        while (true)
        {
            JsonText text = JsonText.Parse(content);
            if (Find(text).FirstOrDefault() is not Found found)
            {
                return content;
            }

            content = Cut(text, found, rootBefore);
        }
    }

    // Whatever only our hook kept from being empty goes with it.
    private static byte[] Cut(JsonText text, Found found, JsonSpan? rootBefore)
    {
        if (found.Hook != found.Item)
        {
            // Not null: the hook was found inside it.
            JsonSpan list = found.Item.Member(HooksName)!;
            bool isWrapperOurs = found.Item.Items.All(member => member.Name is HooksName or MatcherName);
            if ((list.Items.Count > 1) || !isWrapperOurs)
            {
                return text.Remove(list, list.Items.IndexOf(found.Hook));
            }
        }

        JsonSpan? groupBefore = rootBefore?.Member(found.Group.Name);
        if ((found.Event.Items.Count > 1) || (groupBefore?.Member(found.Event.Name) != null))
        {
            return text.Remove(found.Event, found.Event.Items.IndexOf(found.Item));
        }

        bool holdsMore = found.Group.Items.Any(member => (member != found.Event) && (member.Name != EnabledName));
        return holdsMore || (groupBefore != null)
            ? text.Remove(found.Group, found.Group.Items.IndexOf(found.Event))
            : text.Remove(text.Root, text.Root.Items.IndexOf(found.Group));
    }

    private (JsonText, JsonSpan, string)? MovedHook(JsonText text, Func<string, string, string?> movedCommand)
    {
        foreach (Found found in Find(text))
        {
            if ((movedCommand(found.Command, found.Reports) is string command)
                && (found.Hook.Member(CommandName) is JsonSpan written))
            {
                return (text, written, command);
            }
        }

        return null;
    }

    private IEnumerable<Found> Find(JsonText text)
    {
        if (text.Root.Kind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"Expected an object and found {text.Root.Kind}.");
        }

        foreach (JsonSpan group in text.Root.Items)
        {
            // Throws for a name used twice, where nobody can say which one counts.
            text.Root.MemberIndex(group.Name);
            if (group.Kind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (JsonSpan items in group.Items)
            {
                group.MemberIndex(items.Name);
                if (items.Kind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (JsonSpan item in items.Items)
                {
                    foreach (JsonSpan hook in HooksIn(item))
                    {
                        if (OwnCommand(text, hook) is (string command, string reports))
                        {
                            yield return new Found(group, items, item, hook, command, reports);
                        }
                    }
                }
            }
        }
    }

    // The hooks of a matcher, or the item itself where there is none.
    private static IReadOnlyList<JsonSpan> HooksIn(JsonSpan item)
        => (item.Kind == JsonValueKind.Object) && (item.Member(HooksName) is { Kind: JsonValueKind.Array } list)
            ? list.Items
            : new[] { item };

    private (string Command, string Reports)? OwnCommand(JsonText text, JsonSpan span)
    {
        if (span.Kind != JsonValueKind.Object)
        {
            return null;
        }

        try
        {
            JsonElement hook = text.Value(span);
            bool isCommand = !hook.TryGetProperty(TypeName, out _)
                || (CompanionEventReader.TryText(hook, TypeName, out string type) && (type == CommandName));
            return isCommand
                && CompanionEventReader.TryText(hook, CommandName, out string command)
                && (_ownEvent(command) is string reports)
                ? (command, reports)
                : null;
        }
        catch (InvalidOperationException)
        {
            // A string holding half of a surrogate pair, which nothing of ours does.
            return null;
        }
    }

    // Holds our hooks and nothing anyone else put there.
    private bool IsOurs(JsonText text, JsonSpan group)
        => group.Items.All(member => member.Kind == JsonValueKind.Array
            ? member.Items.All(item => HooksIn(item).All(hook => OwnCommand(text, hook) != null))
            : member.Name == EnabledName);

    private static string FreeName(JsonSpan root, string name)
    {
        string free = name;
        for (int copy = 2; root.MemberIndex(free) >= 0; copy++)
        {
            free = $"{name}-{copy}";
        }

        return free;
    }

    // Hook is Item itself where no matcher wraps it.
    private sealed record Found(
        JsonSpan Group, JsonSpan Event, JsonSpan Item, JsonSpan Hook, string Command, string Reports);
}
