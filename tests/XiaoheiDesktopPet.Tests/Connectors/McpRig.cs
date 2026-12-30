using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Connectors;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

// One tool of its own for an MCP entry: its config, and a data folder with a made-up token, all in a temporary folder.
internal sealed class McpRig : IDisposable
{
    public const string Claude = "claude-code";
    public const string Antigravity = "antigravity";
    public const string Name = "xiaohei-desktop-pet";

    public static readonly string Token = new('A', 64);
    public static readonly string OtherToken = new('B', 64);

    public TemporaryDirectory Root { get; } = new();
    public string Tool { get; }
    public int Port { get; set; } = 27420;
    public FakeTimeProvider Time { get; } = new();
    public string Home => Root.File("home");
    public string ClaudeDirectory => Path.Combine(Home, ".claude");
    public string ConfigDirectory => IsClaude ? Home : Path.Combine(Home, ".gemini", "config");
    public string ConfigPath => Path.Combine(ConfigDirectory, IsClaude ? ".claude.json" : "mcp_config.json");
    public string DataRoot => Root.File("data");
    public string UrlKey => IsClaude ? "url" : "serverUrl";

    private bool IsClaude => Tool == Claude;

    public McpRig(string tool)
    {
        Tool = tool;
        Directory.CreateDirectory(IsClaude ? ClaudeDirectory : ConfigDirectory);
        SetToken(Token);
    }

    public void SetToken(string token)
    {
        Directory.CreateDirectory(DataRoot);
        File.WriteAllText(Path.Combine(DataRoot, CompanionToken.FileName), token);
    }

    public McpConnector Connector(Func<string, string?>? linkTarget = null)
    {
        McpConnector connector = IsClaude
            ? new ClaudeCodeMcpConnector(
                Home, ClaudeDirectory, Root.File("bin"), DataRoot, () => Port, Time, linkTarget)
            : new AntigravityMcpConnector(
                ConfigDirectory, new[] { Root.File("agy.exe") }, DataRoot, () => Port, Time, linkTarget);
        // Never the real config of whoever runs the tests.
        Assert.StartsWith(Path.GetTempPath(), connector.ConfigPath, StringComparison.OrdinalIgnoreCase);
        return connector;
    }

    public string Url => $"http://127.0.0.1:{Port}/mcp";

    public string EntryText(string? url = null, string? token = null)
    {
        string type = IsClaude ? "\"type\": \"http\", " : string.Empty;
        return $"{{{type}\"{UrlKey}\": \"{url ?? Url}\", "
            + $"\"headers\": {{\"Authorization\": \"Bearer {token ?? Token}\"}}}}";
    }

    public void Write(string text) => File.WriteAllBytes(ConfigPath, Encoding.UTF8.GetBytes(text));

    public byte[] Bytes => File.ReadAllBytes(ConfigPath);

    public string Text => Encoding.UTF8.GetString(Bytes);

    public JsonObject Document => JsonNode.Parse(Text.TrimStart('\uFEFF'))!.AsObject();

    public JsonObject Entry => Document["mcpServers"]![Name]!.AsObject();

    public string[] Backups()
        => Directory.GetFiles(ConfigDirectory, "*.bak").Order(StringComparer.Ordinal).ToArray();

    public void Dispose()
    {
        foreach (string file in Directory.GetFiles(Root.Path, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Root.Dispose();
    }
}
