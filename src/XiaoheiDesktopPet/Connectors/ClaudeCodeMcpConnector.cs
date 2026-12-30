using System.IO;
using System.Text.Json.Nodes;

namespace XiaoheiDesktopPet.Connectors;

// User-level servers sit in .claude.json, which Claude Code also rewrites while it runs and which holds account
// data: in the home folder itself, not in .claude.
public sealed class ClaudeCodeMcpConnector : McpConnector
{
    private const string ConfigName = ".claude.json";
    private const string HttpType = "http";
    private const string HttpTypeAlias = "streamable-http";

    private readonly string? _claudeDirectory;
    private readonly string _searchPath;

    public ClaudeCodeMcpConnector(
        string? configDirectory,
        string? claudeDirectory,
        string searchPath,
        string dataRoot,
        Func<int> port,
        TimeProvider time,
        Func<string, string?>? linkTarget = null)
        : base(configDirectory, ConfigName, dataRoot, port, time, linkTarget)
    {
        _claudeDirectory = claudeDirectory;
        _searchPath = searchPath;
    }

    public static ClaudeCodeMcpConnector ForThisUser(string dataRoot, Func<int> port)
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        (string? home, string? claude) =
            DirectoriesFrom(Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR"), profile);
        return new ClaudeCodeMcpConnector(
            home,
            claude,
            ClaudeCodeConnector.SearchPathFor(profile),
            dataRoot,
            port,
            TimeProvider.System);
    }

    // Where .claude.json lies, and the folder whose presence says Claude Code is here.
    public static (string? Home, string? Claude) DirectoriesFrom(string? claudeConfigDirectory, string userProfile)
    {
        string? claude = ClaudeCodeConnector.ConfigDirectoryFrom(claudeConfigDirectory, userProfile);
        return (string.IsNullOrEmpty(claudeConfigDirectory) ? userProfile : claude, claude);
    }

    private protected override IReadOnlyList<string> UrlKeys { get; } = new[] { "url" };

    private protected override bool HasOwnType(string? type) => type is HttpType or HttpTypeAlias;

    private protected override JsonObject NewEntry(string url, JsonObject headers)
        => new() { ["type"] = HttpType, ["url"] = url, ["headers"] = headers };

    // The home folder is always there, so it says nothing.
    private protected override bool IsFound(bool isPresent) => isPresent;

    protected override (bool IsPresent, Version? Version) Find()
    {
        bool isPresent = ClaudeCodeInstall.Find(_searchPath).IsPresent
            || Directory.Exists(_claudeDirectory)
            || File.Exists(ConfigPath);
        return (isPresent, null);
    }
}
