using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace XiaoheiDesktopPet.Services;

// Everything public reads or writes the disk, so a window calls it off its own thread.
public sealed class ClaudeCodeConnector
{
    public const string Source = "claude-code";

    private const string SettingsName = "settings.json";
    private const string PetExeName = "XiaoheiDesktopPet.exe";
    private const string HostExeName = "dotnet.exe";
    private const string InterruptEvent = "Interrupt";
    private const int HookTimeoutSeconds = 5;
    private const int BackupsSearched = 10;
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

    private readonly string? _directory;
    private readonly ConfigFile? _file;
    private readonly string _exePath;
    private readonly string _searchPath;
    private readonly CommandHooks _hooks;

    public string? ConfigPath { get; }

    private static byte[] NothingYet => "{}\n"u8.ToArray();

    public ClaudeCodeConnector(
        string? configDirectory,
        string exePath,
        string searchPath,
        TimeProvider time,
        Func<string, string?>? linkTarget = null)
    {
        _directory = configDirectory;
        _exePath = exePath;
        _searchPath = searchPath;
        _hooks = new CommandHooks(IsOwn);
        if (configDirectory != null)
        {
            ConfigPath = Path.Combine(configDirectory, SettingsName);
            _file = new ConfigFile(ConfigPath, time, linkTarget);
        }
    }

    public static ClaudeCodeConnector ForThisUser()
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new ClaudeCodeConnector(
            ConfigDirectoryFrom(Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR"), profile),
            Environment.ProcessPath ?? string.Empty,
            // The native installer's folder, in case it never made it onto the search path.
            $"{Environment.GetEnvironmentVariable("PATH")};{Path.Combine(profile, ".local", "bin")}",
            TimeProvider.System);
    }

    // Null when the variable names a folder that depends on where Claude Code is started.
    public static string? ConfigDirectoryFrom(string? claudeConfigDirectory, string userProfile)
    {
        if (string.IsNullOrEmpty(claudeConfigDirectory))
        {
            return Path.Combine(userProfile, ".claude");
        }

        return Path.IsPathFullyQualified(claudeConfigDirectory) ? claudeConfigDirectory : null;
    }

    public ConnectorSnapshot Inspect()
    {
        ClaudeCodeInstall install = ClaudeCodeInstall.Find(_searchPath);
        var unreadable = new ConnectorSnapshot(ConnectorState.Unreadable)
        {
            Version = install.Version,
            CanBeCommand = CanBeTheCommand(_exePath)
        };
        if (_file == null)
        {
            return unreadable with { Problem = ConfigOutcome.Unsupported };
        }

        try
        {
            byte[]? content = _file.Read();
            if ((content == null) && !IsFound(install))
            {
                return unreadable with { State = ConnectorState.NotFound };
            }

            return Describe(content ?? NothingYet, install.Version) with { CanBeCommand = unreadable.CanBeCommand };
        }
        catch (JsonException)
        {
            return unreadable with { Problem = ConfigOutcome.Invalid };
        }
        catch (InvalidDataException)
        {
            return unreadable with { Problem = ConfigOutcome.UnexpectedShape };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return unreadable with { Problem = ConfigOutcome.Unavailable };
        }
    }

    public ConfigWrite Connect()
    {
        ClaudeCodeInstall install = ClaudeCodeInstall.Find(_searchPath);
        if ((_file == null) || IsTooOld(install.Version) || !CanBeTheCommand(_exePath))
        {
            return new ConfigWrite(ConfigOutcome.Unsupported);
        }

        if (!IsFound(install))
        {
            return new ConfigWrite(ConfigOutcome.Unavailable);
        }

        return _file.Change(content => Connected(content ?? NothingYet, EventsFor(install.Version)));
    }

    public ConfigWrite Disconnect()
        => _file?.Change(content => content == null ? null : Disconnected(_file, content))
            ?? new ConfigWrite(ConfigOutcome.Unsupported);

    // The same entries for someone who would rather paste them.
    public string Snippet()
        => Encoding.UTF8.GetString(Connected(NothingYet, EventsFor(ClaudeCodeInstall.Find(_searchPath).Version)));

    public static bool IsTooOld(Version? version) => (version != null) && (version < FirstWithArguments);

    private static bool CanBeTheCommand(string exePath)
    {
        string name = Path.GetFileName(exePath);
        return (name.Length > 0) && !name.Equals(HostExeName, StringComparison.OrdinalIgnoreCase);
    }

    private bool IsFound(ClaudeCodeInstall install) => install.IsPresent || Directory.Exists(_directory);

    private static IEnumerable<string> EventsFor(Version? version)
        => version >= FirstWithInterrupt ? Events.Append(InterruptEvent) : Events;

    private ConnectorSnapshot Describe(byte[] content, Version? version)
    {
        IReadOnlyList<(string Event, string Command)> own = _hooks.Own(content);
        // Also the check that every event we would add to has the expected shape.
        bool isComplete = Connected(content, EventsFor(version)) == content;
        string? elsewhere = own
            .Select(hook => hook.Command)
            .FirstOrDefault(command => !CommandHooks.IsSamePath(command, _exePath));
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

    private byte[] Connected(byte[] content, IEnumerable<string> events)
        => _hooks.Add(content, events, _exePath, NewHook);

    // With nothing else changed since it was connected, the file from before comes back byte for byte.
    private byte[]? Disconnected(ConfigFile file, byte[] content)
    {
        if (_hooks.Own(content).Count == 0)
        {
            return content;
        }

        byte[]? before = null;
        foreach (string backup in file.Backups().Take(BackupsSearched))
        {
            if (WithoutOurs(backup) is not byte[] original)
            {
                continue;
            }

            if (IsConnectingOf(original, content))
            {
                return original;
            }

            before ??= original;
        }

        // A file connecting made goes again, unless it is the far end of a link, which would be left pointing
        // at nothing.
        bool isOursAlone = (before == null) && IsConnectingOf(NothingYet, content) && !file.IsLink;
        return isOursAlone ? null : _hooks.Remove(content, before);
    }

    private byte[]? WithoutOurs(string backup)
    {
        try
        {
            byte[] original = File.ReadAllBytes(backup);
            return _hooks.Own(original).Count == 0 ? original : null;
        }
        catch (Exception exception)
            when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            return null;
        }
    }

    private bool IsConnectingOf(byte[] original, byte[] connected)
        => Connected(original, Events).AsSpan().SequenceEqual(connected)
            || Connected(original, Events.Append(InterruptEvent)).AsSpan().SequenceEqual(connected);

    private JsonObject NewHook() => new()
    {
        [TypeName] = CommandName,
        [CommandName] = _exePath,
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

        string name = Path.GetFileName(command);
        return arguments.EnumerateArray()
                .Select(argument => argument.ValueKind == JsonValueKind.String ? argument.GetString() : null)
                .SequenceEqual(Arguments)
            && (name.Equals(PetExeName, StringComparison.OrdinalIgnoreCase)
                || name.Equals(Path.GetFileName(_exePath), StringComparison.OrdinalIgnoreCase));
    }
}
