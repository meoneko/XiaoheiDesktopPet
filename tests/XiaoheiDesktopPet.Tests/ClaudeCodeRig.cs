using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Connectors;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

// A Claude Code of its own: a config folder and a pretend install, both inside one temporary folder.
internal sealed class ClaudeCodeRig : IDisposable
{
    public const string KnowsInterrupt = "2.1.335";

    public TemporaryDirectory Root { get; } = new();
    public string ConfigDirectory => Root.File("claude config");
    public string ConfigPath => Path.Combine(ConfigDirectory, "settings.json");
    public string InstallDirectory => Root.File("bin");
    public string Exe { get; set; }
    public FakeTimeProvider Time { get; } = new();

    public ClaudeCodeRig()
    {
        Exe = Root.File(Path.Combine("pet folder", "XiaoheiDesktopPet.exe"));
        Directory.CreateDirectory(ConfigDirectory);
        Install(KnowsInterrupt);
    }

    // As npm lays it out: a launcher on the search path and the version in the package beside it.
    public void Install(string? version, string? directory = null)
    {
        directory ??= InstallDirectory;
        string package = Path.Combine(directory, "node_modules", "@anthropic-ai", "claude-code");
        Directory.CreateDirectory(package);
        File.WriteAllText(Path.Combine(directory, "claude.cmd"), "@echo off");
        File.WriteAllText(
            Path.Combine(package, "package.json"), version == null ? "{}" : $"{{ \"version\": \"{version}\" }}");
    }

    public void Uninstall() => Directory.Delete(InstallDirectory, recursive: true);

    public ClaudeCodeConnector Connector() => Connector(InstallDirectory);

    public ClaudeCodeConnector Connector(string searchPath)
    {
        var connector = new ClaudeCodeConnector(ConfigDirectory, Exe, searchPath, Time);
        // Never the real config of whoever runs the tests.
        Assert.StartsWith(Path.GetTempPath(), connector.ConfigPath, StringComparison.OrdinalIgnoreCase);
        return connector;
    }

    public void Write(string text) => File.WriteAllBytes(ConfigPath, Encoding.UTF8.GetBytes(text));

    public byte[] Bytes => File.ReadAllBytes(ConfigPath);

    public string Text => Encoding.UTF8.GetString(Bytes);

    public JsonObject Document => JsonNode.Parse(Text.TrimStart('\uFEFF'))!.AsObject();

    public string[] Backups()
        => Directory.GetFiles(ConfigDirectory, "settings.json.*.bak").Order(StringComparer.Ordinal).ToArray();

    public string[] Files()
        => Directory.GetFiles(ConfigDirectory).Select(file => Path.GetFileName(file)).Order().ToArray();

    public void Dispose()
    {
        foreach (string file in Directory.GetFiles(Root.Path, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Root.Dispose();
    }
}
