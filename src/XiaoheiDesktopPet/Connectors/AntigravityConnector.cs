using System.IO;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace XiaoheiDesktopPet.Connectors;

public sealed class AntigravityConnector : ToolConnector
{
    private const string DataName = ".gemini";
    private const string ConfigName = "hooks.json";
    private const string GroupName = "xiaohei-desktop-pet";
    private const string ToolEvent = "PostToolUse";
    private const int HookTimeoutSeconds = 5;
    // Safe for cmd.exe without quotes, besides letters and digits.
    private const string BarePunctuation = @"\:._-~";

    private static readonly char[] ExpandedByCmd = { '%', '!' };

    // Only the two shapes Command writes. Anything looser could take a program chained in front for a part of
    // our path, and a repair would then cut it off.
    private static readonly Regex OwnCommand = new(
        @"\A(?:@""(?<exe>[^""\0]+)""|(?<exe>[\p{L}\p{Nd}\\:._~\-]+)) "
        + $"{HookRelay.Switch} {HookRelay.SourceOption} {AntigravityPayload.Source} "
        + $@"{AntigravityPayload.EventOption} (?<event>[A-Za-z]+)\z");

    private readonly IReadOnlyList<string> _installTraces;
    private readonly AntigravityHooks _hooks;

    public AntigravityConnector(
        string? configDirectory,
        string exePath,
        IReadOnlyList<string> installTraces,
        TimeProvider time,
        Func<string, string?>? linkTarget = null)
        : base(configDirectory, ConfigName, exePath, time, linkTarget)
    {
        _installTraces = installTraces;
        _hooks = new AntigravityHooks(command => OwnParts(command)?.Event);
    }

    public static AntigravityConnector ForThisUser()
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new AntigravityConnector(
            ConfigDirectoryFrom(profile),
            Environment.ProcessPath ?? string.Empty,
            InstallTraces(profile),
            TimeProvider.System);
    }

    internal static IReadOnlyList<string> InstallTraces(string profile)
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string data = Path.Combine(profile, DataName);
        return new[]
        {
            Path.Combine(local, "Programs", "antigravity", "Antigravity.exe"),
            Path.Combine(local, "Programs", "Antigravity IDE", "Antigravity IDE.exe"),
            Path.Combine(local, "agy", "bin", "agy.exe"),
            Path.Combine(data, "antigravity"),
            Path.Combine(data, "antigravity-cli"),
            Path.Combine(data, "antigravity-ide")
        };
    }

    // Null rather than a folder that depends on where the pet was started.
    public static string? ConfigDirectoryFrom(string userProfile)
        => Path.IsPathFullyQualified(userProfile) ? Path.Combine(userProfile, DataName, "config") : null;

    protected override bool CanBeCommand => base.CanBeCommand && !HasUnsafePath;

    // cmd.exe expands these even inside quotes, and could then start something else.
    private bool HasUnsafePath => ExePath.IndexOfAny(ExpandedByCmd) >= 0;

    private bool NeedsQuotes
        => !ExePath.All(character => char.IsLetterOrDigit(character) || BarePunctuation.Contains(character));

    protected override (bool IsPresent, Version? Version) Find() => (_installTraces.Any(Path.Exists), null);

    protected override ConnectorSnapshot WithProgramFacts(ConnectorSnapshot found)
        => base.WithProgramFacts(found) with { HasUnsafePath = HasUnsafePath, HasQuotedPath = NeedsQuotes };

    protected override ConnectorSnapshot Describe(byte[] content, Version? version)
    {
        var own = _hooks.Own(content);
        string? elsewhere = own
            .Select(hook => OwnParts(hook.Command)?.Exe)
            .FirstOrDefault(exe => (exe != null) && !CommandHooks.IsSamePath(exe, ExePath));
        ConnectorState state = ConnectorState.NotConnected;
        if (elsewhere != null)
        {
            state = ConnectorState.OtherFolder;
        }
        // Connecting again changes nothing. It also checks the shape of what it would add to.
        else if ((own.Count > 0) && (Connected(content, version) == content))
        {
            state = ConnectorState.Connected;
        }

        return new ConnectorSnapshot(state)
        {
            HasOwnEntries = own.Count > 0,
            HooksDisabled = own.Any(hook => !hook.IsEnabled),
            OtherExe = elsewhere
        };
    }

    // The command names the event, because not every version puts it in the payload. With no program path a
    // command of ours could not be told apart from nothing, and adding would never end.
    protected override byte[] Connected(byte[] content, Version? version)
        => ExePath.Length == 0
            ? content
            : _hooks.Add(content, AntigravityPayload.Events, GroupName, NewItem, MovedCommand);

    protected override bool HasOwn(byte[] content) => _hooks.Own(content).Count > 0;

    // Both are connected first, so a pet that has moved since still finds the file from before.
    protected override bool IsConnectingOf(byte[] original, byte[] connected)
    {
        try
        {
            return Connected(original, null).AsSpan().SequenceEqual(Connected(connected, null));
        }
        catch (InvalidDataException)
        {
            // Changed into a shape nothing can be added to, which must not stop the removing.
            return false;
        }
    }

    protected override byte[] Removed(byte[] content, byte[]? before) => _hooks.Remove(content, before);

    // A leading @ keeps cmd /c from stripping the quotes around a path with & ( ) ^ and the like.
    private string Command(string eventName)
    {
        string program = NeedsQuotes ? $"@\"{ExePath}\"" : ExePath;
        return $"{program} {HookRelay.Switch} {HookRelay.SourceOption} {AntigravityPayload.Source} "
            + $"{AntigravityPayload.EventOption} {eventName}";
    }

    private JsonNode NewItem(string eventName)
    {
        var hook = new JsonObject
        {
            ["type"] = "command",
            ["command"] = Command(eventName),
            ["timeout"] = HookTimeoutSeconds
        };
        return eventName == ToolEvent
            ? new JsonObject { ["matcher"] = "*", ["hooks"] = new JsonArray(hook) }
            : hook;
    }

    private string? MovedCommand(string command, string eventName)
        => (OwnParts(command) is (string exe, _)) && !CommandHooks.IsSamePath(exe, ExePath)
            ? Command(eventName)
            : null;

    // Ours by the whole command line and the program's name, wherever the pet's folder was.
    private (string Exe, string Event)? OwnParts(string command)
    {
        Match match = OwnCommand.Match(command);
        return match.Success && IsPetProgram(match.Groups["exe"].Value)
            ? (match.Groups["exe"].Value, match.Groups["event"].Value)
            : null;
    }
}
