using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Companion;

namespace XiaoheiDesktopPet.Connectors;

public sealed class ClaudeCodeConnector : ToolConnector
{
    public const string Source = "claude-code";

    private const string SettingsName = "settings.json";
    private const string InterruptEvent = "Interrupt";
    private const int HookTimeoutSeconds = 5;
    private const string TypeName = "type";
    private const string CommandName = "command";
    private const string ArgumentsName = "args";

    // Older ones ignore "args" and would start the pet itself on every event.
    public static readonly Version FirstWithArguments = new(2, 1, 139);
    // Older ones warn at every start that they do not know the event.
    public static readonly Version FirstWithInterrupt = new(2, 1, 335);

    private static readonly string[] Arguments = { HookRelay.Switch, HookRelay.SourceOption, Source };
    private static readonly string[] Events =
    {
        "UserPromptSubmit", "PreToolUse", "PostToolUse", "PostToolUseFailure", "PermissionRequest", "PermissionDenied",
        "Stop", "StopFailure", "SessionEnd"
    };

    private readonly string _searchPath;
    private readonly CommandHooks _hooks;

    public ClaudeCodeConnector(
        string? configDirectory,
        string exePath,
        string searchPath,
        TimeProvider time,
        Func<string, string?>? linkTarget = null)
        : base(configDirectory, SettingsName, exePath, time, linkTarget)
    {
        _searchPath = searchPath;
        _hooks = new CommandHooks(IsOwn);
    }

    public static ClaudeCodeConnector ForThisUser()
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new ClaudeCodeConnector(
            ConfigDirectoryFrom(Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR"), profile),
            Environment.ProcessPath ?? string.Empty,
            SearchPathFor(profile),
            TimeProvider.System);
    }

    // With the native installer's folder, in case it never made it onto the search path.
    internal static string SearchPathFor(string userProfile)
        => $"{Environment.GetEnvironmentVariable("PATH")};{Path.Combine(userProfile, ".local", "bin")}";

    // Null when the variable names a folder that depends on where Claude Code is started.
    public static string? ConfigDirectoryFrom(string? claudeConfigDirectory, string userProfile)
    {
        if (string.IsNullOrEmpty(claudeConfigDirectory))
        {
            return Path.Combine(userProfile, ".claude");
        }

        return Path.IsPathFullyQualified(claudeConfigDirectory) ? claudeConfigDirectory : null;
    }

    public static bool IsTooOld(Version? version) => (version != null) && (version < FirstWithArguments);

    public override bool Supports(Version? version) => !IsTooOld(version);

    protected override (bool IsPresent, Version? Version) Find()
    {
        ClaudeCodeInstall install = ClaudeCodeInstall.Find(_searchPath);
        return (install.IsPresent, install.Version);
    }

    private static IEnumerable<string> EventsFor(Version? version)
        => version >= FirstWithInterrupt ? Events.Append(InterruptEvent) : Events;

    protected override ConnectorSnapshot Describe(byte[] content, Version? version)
    {
        IReadOnlyList<(string Event, string Command)> own = _hooks.Own(content);
        // Also the check that every event we would add to has the expected shape.
        bool isComplete = Connected(content, version) == content;
        string? elsewhere = own
            .Select(hook => hook.Command)
            .FirstOrDefault(command => !CommandHooks.IsSamePath(command, ExePath));
        ConnectorState state = ConnectorState.NotConnected;
        if (elsewhere != null)
        {
            state = ConnectorState.OtherFolder;
        }
        else if (Events.All(name => own.Any(hook => hook.Event == name)))
        {
            state = ConnectorState.Connected;
        }

        return new ConnectorSnapshot(state)
        {
            Version = version,
            HasOwnEntries = own.Count > 0,
            IsOutdated = (state == ConnectorState.Connected) && !isComplete,
            HooksDisabled = IsTurnedOff(content),
            OtherExe = elsewhere
        };
    }

    private static bool IsTurnedOff(byte[] content)
    {
        JsonText text = JsonText.Parse(content);
        return text.Root.Member("disableAllHooks")?.Kind == JsonValueKind.True;
    }

    protected override byte[] Connected(byte[] content, Version? version) => Added(content, EventsFor(version));

    protected override bool HasOwn(byte[] content) => _hooks.Own(content).Count > 0;

    protected override bool IsConnectingOf(byte[] original, byte[] connected)
        => Added(original, Events).AsSpan().SequenceEqual(connected)
            || Added(original, Events.Append(InterruptEvent)).AsSpan().SequenceEqual(connected);

    protected override byte[] Removed(byte[] content, byte[]? before) => _hooks.Remove(content, before);

    private byte[] Added(byte[] content, IEnumerable<string> events)
        => _hooks.Add(content, events, ExePath, NewHook);

    private JsonObject NewHook() => new()
    {
        [TypeName] = CommandName,
        [CommandName] = ExePath,
        [ArgumentsName] = new JsonArray(Arguments.Select(argument => (JsonNode?)JsonValue.Create(argument)).ToArray()),
        ["timeout"] = HookTimeoutSeconds
    };

    // Ours by both the program's name and the exact arguments, wherever the pet's folder was.
    private bool IsOwn(JsonElement hook)
    {
        if (!CompanionEventReader.TryText(hook, TypeName, out string type)
            || (type != CommandName)
            || !CompanionEventReader.TryText(hook, CommandName, out string command)
            || command.Contains('\0')
            || !hook.TryGetProperty(ArgumentsName, out JsonElement arguments)
            || (arguments.ValueKind != JsonValueKind.Array))
        {
            return false;
        }

        return arguments.EnumerateArray()
                .Select(argument => argument.ValueKind == JsonValueKind.String ? argument.GetString() : null)
                .SequenceEqual(Arguments)
            && IsPetProgram(command);
    }
}
