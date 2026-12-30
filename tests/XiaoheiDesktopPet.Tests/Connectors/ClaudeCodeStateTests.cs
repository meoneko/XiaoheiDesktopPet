using System;
using System.IO;
using System.Linq;
using System.Text;
using XiaoheiDesktopPet.Connectors;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

// What the row finds and when connecting is refused.
public sealed class ClaudeCodeStateTests : IDisposable
{
    private readonly ClaudeCodeRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public void With_no_file_connecting_makes_one_and_disconnecting_takes_it_away()
    {
        Assert.Equal(ConnectorState.NotConnected, _rig.Connector().Inspect().State);

        Assert.Equal(ConfigOutcome.Changed, _rig.Connector().Connect().Outcome);
        Assert.Equal(new[] { "settings.json" }, _rig.Files());
        byte[] connected = _rig.Bytes;

        ConfigWrite removed = _rig.Connector().Disconnect();

        Assert.False(File.Exists(_rig.ConfigPath));
        Assert.Equal(connected, File.ReadAllBytes(removed.BackupPath!));
    }

    [Fact]
    public void A_missing_config_folder_is_made_when_claude_is_installed()
    {
        Directory.Delete(_rig.ConfigDirectory);

        Assert.Equal(ConnectorState.NotConnected, _rig.Connector().Inspect().State);
        Assert.Equal(ConfigOutcome.Changed, _rig.Connector().Connect().Outcome);
    }

    [Fact]
    public void Without_a_config_folder_or_a_claude_it_is_not_found_and_nothing_is_made()
    {
        Directory.Delete(_rig.ConfigDirectory);
        _rig.Uninstall();

        Assert.Equal(ConnectorState.NotFound, _rig.Connector().Inspect().State);
        Assert.Equal(ConfigOutcome.Unavailable, _rig.Connector().Connect().Outcome);
        Assert.False(Directory.Exists(_rig.ConfigDirectory));
    }

    [Theory]
    [InlineData("", ConfigOutcome.Invalid)]
    [InlineData("  \n", ConfigOutcome.Invalid)]
    [InlineData("{\"a\":", ConfigOutcome.Invalid)]
    [InlineData("{} x", ConfigOutcome.Invalid)]
    [InlineData("{\n  // note\n}", ConfigOutcome.Invalid)]
    [InlineData("{\"a\":1,}", ConfigOutcome.Invalid)]
    [InlineData("[]", ConfigOutcome.UnexpectedShape)]
    [InlineData("null", ConfigOutcome.UnexpectedShape)]
    [InlineData("{\"hooks\": \"no\"}", ConfigOutcome.UnexpectedShape)]
    [InlineData("{\"hooks\": []}", ConfigOutcome.UnexpectedShape)]
    [InlineData("{\"hooks\": null}", ConfigOutcome.UnexpectedShape)]
    [InlineData("{\"hooks\": {\"Stop\": {}}}", ConfigOutcome.UnexpectedShape)]
    [InlineData("{\"hooks\": {}, \"hooks\": {}}", ConfigOutcome.UnexpectedShape)]
    [InlineData("{\"hooks\": {\"Stop\": [], \"Stop\": []}}", ConfigOutcome.UnexpectedShape)]
    [InlineData("{\"\\ud800\": 1}", ConfigOutcome.Invalid)]
    public void A_file_it_cannot_understand_is_left_alone(string content, ConfigOutcome expected)
    {
        _rig.Write(content);
        byte[] before = _rig.Bytes;

        Assert.Equal(expected, _rig.Connector().Connect().Outcome);

        Assert.Equal(before, _rig.Bytes);
        Assert.Equal(new[] { "settings.json" }, _rig.Files());
        ConnectorSnapshot found = _rig.Connector().Inspect();
        Assert.Equal(ConnectorState.Unreadable, found.State);
        Assert.Equal(expected, found.Problem);
    }

    [Fact]
    public void Text_that_is_not_utf8_is_left_alone()
    {
        foreach (byte[] content in new[]
        {
            Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("{}")).ToArray(),
            new byte[] { (byte)'{', (byte)'"', 0xFF, (byte)'"', (byte)':', (byte)'1', (byte)'}' }
        })
        {
            File.WriteAllBytes(_rig.ConfigPath, content);

            Assert.Equal(ConfigOutcome.Invalid, _rig.Connector().Connect().Outcome);

            Assert.Equal(content, _rig.Bytes);
        }
    }

    [Theory]
    [InlineData("2.1.138")]
    [InlineData("1.0.90")]
    public void A_claude_too_old_for_args_is_not_connected(string version)
    {
        _rig.Install(version);
        _rig.Write("{}");

        Assert.Equal(ConfigOutcome.Unsupported, _rig.Connector().Connect().Outcome);

        Assert.Equal("{}", _rig.Text);
    }

    [Theory]
    [InlineData("2.1.139", false)]
    [InlineData("2.1.334", false)]
    [InlineData("2.1.335", true)]
    [InlineData("3.0.0", true)]
    [InlineData(null, false)]
    [InlineData("nightly", false)]
    public void Interrupt_is_added_only_for_a_claude_known_to_have_it(string? version, bool isAdded)
    {
        _rig.Install(version);

        _rig.Connector().Connect();

        Assert.Equal(isAdded, _rig.Document["hooks"]!["Interrupt"] != null);
        Assert.Equal(ConnectorState.Connected, _rig.Connector().Inspect().State);
    }

    [Fact]
    public void The_oldest_claude_on_the_search_path_decides()
    {
        string second = _rig.Root.File("second");
        _rig.Install("2.1.332", second);
        ClaudeCodeConnector connector = _rig.Connector($"{_rig.InstallDirectory};{second};;relative;\"bad|path\"");

        connector.Connect();

        Assert.Equal(new Version(2, 1, 332), connector.Inspect().Version);
        Assert.Null(_rig.Document["hooks"]!["Interrupt"]);
    }

    [Fact]
    public void After_claude_is_updated_the_row_offers_the_new_event()
    {
        _rig.Install("2.1.332");
        _rig.Connector().Connect();
        Assert.False(_rig.Connector().Inspect().IsOutdated);

        _rig.Install(ClaudeCodeRig.KnowsInterrupt);

        ConnectorSnapshot found = _rig.Connector().Inspect();
        Assert.Equal(ConnectorState.Connected, found.State);
        Assert.True(found.IsOutdated);
        Assert.Equal(ConfigOutcome.Changed, _rig.Connector().Connect().Outcome);
        Assert.False(_rig.Connector().Inspect().IsOutdated);
    }

    [Fact]
    public void An_interrupt_entry_is_removed_even_by_a_claude_that_would_not_add_it()
    {
        _rig.Write("{}");
        _rig.Connector().Connect();
        _rig.Install("2.1.332");

        _rig.Connector().Disconnect();

        Assert.Equal("{}", _rig.Text);
    }

    [Fact]
    public void A_file_that_turns_hooks_off_is_reported()
    {
        _rig.Write("{\"disableAllHooks\": true}");

        Assert.True(_rig.Connector().Inspect().HooksDisabled);
        _rig.Write("{\"disableAllHooks\": false}");
        Assert.False(_rig.Connector().Inspect().HooksDisabled);
    }

    [Fact]
    public void The_dotnet_host_is_not_installed_as_the_pet()
    {
        _rig.Exe = @"C:\Program Files\dotnet\dotnet.exe";

        Assert.Equal(ConfigOutcome.Unsupported, _rig.Connector().Connect().Outcome);
        Assert.False(File.Exists(_rig.ConfigPath));
    }

    [Theory]
    [InlineData(null, @"C:\Users\someone\.claude")]
    [InlineData("", @"C:\Users\someone\.claude")]
    [InlineData(@"D:\elsewhere", @"D:\elsewhere")]
    [InlineData("relative", null)]
    [InlineData("~/claude", null)]
    public void The_config_folder_follows_CLAUDE_CONFIG_DIR(string? variable, string? expected)
    {
        Assert.Equal(expected, ClaudeCodeConnector.ConfigDirectoryFrom(variable, @"C:\Users\someone"));
    }

    [Fact]
    public void Without_a_usable_config_folder_nothing_is_touched()
    {
        var connector = new ClaudeCodeConnector(null, _rig.Exe, _rig.InstallDirectory, _rig.Time);

        Assert.Equal(ConnectorState.Unreadable, connector.Inspect().State);
        Assert.Equal(ConfigOutcome.Unsupported, connector.Inspect().Problem);
        Assert.Equal(ConfigOutcome.Unsupported, connector.Connect().Outcome);
        Assert.Equal(ConfigOutcome.Unsupported, connector.Disconnect().Outcome);
    }
}
