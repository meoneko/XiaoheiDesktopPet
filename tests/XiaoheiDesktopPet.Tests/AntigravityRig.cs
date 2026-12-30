using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Connectors;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

// An Antigravity of its own: a config folder and a pretend install, both inside one temporary folder.
internal sealed class AntigravityRig : IDisposable
{
    public TemporaryDirectory Root { get; } = new();
    public string ConfigDirectory => Root.File(Path.Combine("gemini home", "config"));
    public string ConfigPath => Path.Combine(ConfigDirectory, "hooks.json");
    public string Program => Root.File(Path.Combine("programs", "agy.exe"));
    public string Exe { get; set; }
    public FakeTimeProvider Time { get; } = new();

    public AntigravityRig()
    {
        Exe = Root.File(Path.Combine("pet folder", "XiaoheiDesktopPet.exe"));
        Directory.CreateDirectory(ConfigDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(Program)!);
        File.WriteAllText(Program, string.Empty);
    }

    public void Uninstall()
    {
        File.Delete(Program);
        Directory.Delete(ConfigDirectory, recursive: true);
    }

    public AntigravityConnector Connector()
    {
        var connector = new AntigravityConnector(ConfigDirectory, Exe, new[] { Program }, Time);
        // Never the real config of whoever runs the tests.
        Assert.StartsWith(Path.GetTempPath(), connector.ConfigPath, StringComparison.OrdinalIgnoreCase);
        return connector;
    }

    // The exact text the config must hold for one event.
    public string Command(string eventName)
    {
        // The temporary folder may or may not need quotes by itself; a space always does.
        string program = Exe.Contains(' ') ? $"@\"{Exe}\"" : Exe;
        return $"{program} --hook --source antigravity --event {eventName}";
    }

    public void Write(string text) => File.WriteAllBytes(ConfigPath, Encoding.UTF8.GetBytes(text));

    public byte[] Bytes => File.ReadAllBytes(ConfigPath);

    public string Text => Encoding.UTF8.GetString(Bytes);

    public JsonObject Document => JsonNode.Parse(Text.TrimStart('\uFEFF'))!.AsObject();

    public string[] Backups()
        => Directory.GetFiles(ConfigDirectory, "hooks.json.*.bak").Order(StringComparer.Ordinal).ToArray();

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
