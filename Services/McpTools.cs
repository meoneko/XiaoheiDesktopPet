using System.Text.Json;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

public static class McpTools
{
    public const string SetMood = "set_mood";
    public const string ShowNote = "show_note";
    public const int MaxNoteLength = 140;

    private const string MoodArgument = "mood";
    private const string TextArgument = "text";
    private const string KindArgument = "kind";
    private const string Note = "note";
    private const string Milestone = "milestone";

    // In the order of CompanionMood.
    private static readonly string[] Moods = { "happy", "love", "celebrate", "sad", "angry", "surprised", "sleepy" };

    private static readonly string MoodUsage = $"{SetMood} takes one argument, mood: {string.Join(", ", Moods)}.";
    private static readonly string NoteUsage =
        $"{ShowNote} takes text, a short plain-text note with something visible in it, "
        + $"and an optional kind: {Note} or {Milestone}.";

    public static bool IsKnown(string tool) => tool is SetMood or ShowNote;

    public static JsonArray List()
    {
        return new JsonArray(
            Tool(
                SetMood,
                "Set the pet's mood",
                "Make the desktop pet on the user's screen react for a few seconds. Use it sparingly, when something "
                + "happens that is worth a reaction, such as a task finished or a hard problem solved, "
                + "or something that went wrong or was unexpected.",
                new JsonObject
                {
                    [MoodArgument] = Choice("How the pet reacts.", Moods)
                },
                MoodArgument),
            Tool(
                ShowNote,
                "Show a note by the pet",
                "Show the user a short plain-text note beside their desktop pet for about ten seconds. Use it for a "
                + "brief status or a milestone worth seeing at a glance. The user cannot reply to it, so it is not a "
                + "way to ask anything. Anyone who sees the screen can read it, so leave secrets out.",
                new JsonObject
                {
                    [TextArgument] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = $"One line. Text past {MaxNoteLength} characters is cut."
                    },
                    [KindArgument] = Choice($"{Milestone} marks something finished. Default {Note}.", Note, Milestone)
                },
                TextArgument));
    }

    // The cue the arguments ask for, or null and why not.
    public static CompanionCue? Read(string tool, JsonElement? arguments, out string refusal)
    {
        refusal = tool == SetMood ? MoodUsage : NoteUsage;
        return tool == SetMood ? ReadMood(arguments) : ReadNote(arguments);
    }

    public static JsonObject Result(string text, bool isError)
    {
        return new JsonObject
        {
            ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }),
            ["isError"] = isError
        };
    }

    // Says no more than whether it shows: not why the pet is hidden, nor what the user is doing.
    public static JsonObject Result(CompanionCue cue, CompanionCueOutcome outcome)
    {
        string shown = cue.Note == null
            ? "The pet shows the mood for a few seconds."
            : "The note is on screen for a few seconds.";
        string text = outcome switch
        {
            CompanionCueOutcome.Shown => shown,
            CompanionCueOutcome.Hidden => "Not shown: the pet is hidden. It will not appear later.",
            CompanionCueOutcome.TooSoon => "Not shown: too soon after the previous one. Wait a few seconds.",
            CompanionCueOutcome.Busy => "Not shown: the pet is busy.",
            _ => "Not shown: the pet is closing."
        };
        return Result(text, outcome is not (CompanionCueOutcome.Shown or CompanionCueOutcome.Hidden));
    }

    private static CompanionCue? ReadMood(JsonElement? arguments)
    {
        if ((arguments is not JsonElement given) || !HasOnly(given, MoodArgument)
            || !CompanionEventReader.TryText(given, MoodArgument, out string name))
        {
            return null;
        }

        int mood = Array.IndexOf(Moods, name);
        return mood < 0 ? null : new CompanionCue((CompanionMood)mood, null);
    }

    private static CompanionCue? ReadNote(JsonElement? arguments)
    {
        if ((arguments is not JsonElement given) || !HasOnly(given, TextArgument, KindArgument)
            || !CompanionEventReader.TryText(given, TextArgument, out string text))
        {
            return null;
        }

        string kind = Note;
        if (given.TryGetProperty(KindArgument, out _) && !CompanionEventReader.TryText(given, KindArgument, out kind))
        {
            return null;
        }

        string line = CompanionText.Note(text, MaxNoteLength);
        return (line.Length == 0) || (kind is not (Note or Milestone))
            ? null
            : new CompanionCue(null, new CompanionNote(line, kind == Milestone));
    }

    private static bool HasOnly(JsonElement arguments, params string[] names)
        => arguments.EnumerateObject().All(argument => names.Contains(argument.Name));

    private static JsonObject Choice(string description, params string[] values)
    {
        return new JsonObject
        {
            ["type"] = "string",
            ["enum"] = new JsonArray(values.Select(value => (JsonNode?)JsonValue.Create(value)).ToArray()),
            ["description"] = description
        };
    }

    // Neither tool reads or keeps anything, reaches past this pet, or gives the same effect when repeated.
    private static JsonObject Tool(
        string name, string title, string description, JsonObject properties, string required)
    {
        return new JsonObject
        {
            ["name"] = name,
            ["title"] = title,
            ["description"] = description,
            ["inputSchema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = properties,
                ["required"] = new JsonArray(required),
                ["additionalProperties"] = false
            },
            ["annotations"] = new JsonObject
            {
                ["readOnlyHint"] = false,
                ["destructiveHint"] = false,
                ["idempotentHint"] = false,
                ["openWorldHint"] = false
            }
        };
    }
}
