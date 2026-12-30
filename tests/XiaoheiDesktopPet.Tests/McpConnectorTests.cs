using System;
using System.IO;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Connectors;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class McpConnectorTests
{
    [Theory]
    [InlineData(McpRig.Claude)]
    [InlineData(McpRig.Antigravity)]
    public void A_missing_file_gets_only_the_entry_and_disconnecting_takes_the_file_away(string tool)
    {
        using var rig = new McpRig(tool);

        Assert.Equal(ConfigOutcome.Changed, rig.Connector().Connect().Outcome);

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(rig.EntryText()), rig.Entry));
        Assert.Single(rig.Document);
        Assert.Equal(ConnectorState.Connected, rig.Connector().Inspect().State);
        Assert.Equal(ConfigOutcome.Changed, rig.Connector().Disconnect().Outcome);
        Assert.False(File.Exists(rig.ConfigPath));
    }

    [Theory]
    [InlineData(McpRig.Claude, "{}")]
    [InlineData(McpRig.Claude, "{ }\n")]
    [InlineData(McpRig.Claude, "{\n  \"mcpServers\": {}\n}\n")]
    [InlineData(McpRig.Claude, "\uFEFF{\r\n\t\"numStartups\": 12,\r\n\t\"note\": \"Tiếng Việt\",\r\n\t\"projects\": {}\r\n}")]
    [InlineData(McpRig.Antigravity, "{\"mcpServers\": {\"other\": {\"command\": \"x\"}}}")]
    [InlineData(
        McpRig.Antigravity,
        "{\r\n  \"mcpServers\": {\r\n    \"other\": {\r\n      \"command\": \"x\""
        + "\r\n    }\r\n  }\r\n}\r\n")]
    [InlineData(McpRig.Antigravity, "")]
    [InlineData(McpRig.Antigravity, "  \r\n")]
    public void Connecting_then_disconnecting_gives_back_the_same_bytes(string tool, string original)
    {
        using var rig = new McpRig(tool);
        rig.Write(original);
        byte[] before = rig.Bytes;

        Assert.Equal(ConfigOutcome.Changed, rig.Connector().Connect().Outcome);
        Assert.Equal(ConnectorState.Connected, rig.Connector().Inspect().State);
        Assert.Equal(ConfigOutcome.Changed, rig.Connector().Disconnect().Outcome);

        Assert.Equal(before, rig.Bytes);
    }

    [Theory]
    [InlineData(McpRig.Claude)]
    [InlineData(McpRig.Antigravity)]
    public void Disconnecting_after_other_edits_takes_only_the_entry(string tool)
    {
        using var rig = new McpRig(tool);
        rig.Write("{\n  \"keep\": 1\n}\n");
        rig.Connector().Connect();
        rig.Write(rig.Text.Replace("\"keep\": 1", "\"keep\": 2"));

        Assert.Equal(ConfigOutcome.Changed, rig.Connector().Disconnect().Outcome);

        Assert.Equal("{\n  \"keep\": 2\n}\n", rig.Text);
    }

    [Theory]
    [InlineData(McpRig.Claude)]
    [InlineData(McpRig.Antigravity)]
    public void Connecting_twice_changes_nothing_and_makes_one_backup(string tool)
    {
        using var rig = new McpRig(tool);
        rig.Write("{}");
        rig.Connector().Connect();

        Assert.Equal(ConfigOutcome.Unchanged, rig.Connector().Connect().Outcome);

        Assert.Single(rig.Backups());
    }

    [Theory]
    [InlineData(McpRig.Claude, "{\"type\": \"http\", \"url\": \"https://example.com/mcp\"}")]
    [InlineData(McpRig.Claude, "{\"type\": \"stdio\", \"command\": \"node\"}")]
    [InlineData(McpRig.Claude, "{\"type\": \"http\", \"url\": \"http://127.0.0.1:27420/mcp\"}")]
    [InlineData(
        McpRig.Claude,
        "{\"type\": \"http\", \"url\": \"http://127.0.0.1:27420/mcp\", \"headers\": {\"Authorization\": \"Bearer ${T}\"}}")]
    [InlineData(McpRig.Antigravity, "{\"command\": \"node\"}")]
    [InlineData(McpRig.Antigravity, "{\"serverUrl\": \"http://localhost:27420/mcp\"}")]
    [InlineData(McpRig.Antigravity, "7")]
    public void An_entry_of_the_same_name_that_is_not_ours_is_left_alone(string tool, string entry)
    {
        using var rig = new McpRig(tool);
        rig.Write($"{{\"mcpServers\": {{\"{McpRig.Name}\": {entry}}}}}");
        byte[] before = rig.Bytes;

        ConnectorSnapshot found = rig.Connector().Inspect();
        Assert.Equal(ConnectorState.NameTaken, found.State);
        Assert.False(found.HasOwnEntries);
        Assert.Equal(ConfigOutcome.NameTaken, rig.Connector().Connect().Outcome);
        Assert.Equal(ConfigOutcome.Unchanged, rig.Connector().Disconnect().Outcome);

        Assert.Equal(before, rig.Bytes);
        Assert.Empty(rig.Backups());
    }

    [Theory]
    [InlineData(McpRig.Claude)]
    [InlineData(McpRig.Antigravity)]
    public void After_a_port_change_updating_touches_only_the_url_and_keeps_added_keys(string tool)
    {
        using var rig = new McpRig(tool);
        rig.Connector().Connect();
        rig.Write(rig.Text.Replace("\"headers\"", "\"timeoutSeconds\": 9,\n      \"headers\""));
        string before = rig.Text;
        rig.Port = 30000;

        ConnectorSnapshot found = rig.Connector().Inspect();
        Assert.Equal(ConnectorState.OutOfDate, found.State);
        Assert.False(found.HasOtherToken);
        Assert.Equal(ConfigOutcome.Changed, rig.Connector().Connect().Outcome);

        Assert.Equal(before.Replace(":27420/", ":30000/"), rig.Text);
        Assert.Equal(ConnectorState.Connected, rig.Connector().Inspect().State);
    }

    [Theory]
    [InlineData(McpRig.Claude)]
    [InlineData(McpRig.Antigravity)]
    public void An_entry_with_another_token_is_out_of_date_and_updating_replaces_only_the_token(string tool)
    {
        using var rig = new McpRig(tool);
        rig.Connector().Connect();
        string before = rig.Text;
        rig.SetToken(McpRig.OtherToken);

        ConnectorSnapshot found = rig.Connector().Inspect();
        Assert.Equal(ConnectorState.OutOfDate, found.State);
        Assert.True(found.HasOtherToken);
        rig.Connector().Connect();

        Assert.Equal(before.Replace(McpRig.Token, McpRig.OtherToken), rig.Text);
    }

    [Theory]
    [InlineData(McpRig.Claude)]
    [InlineData(McpRig.Antigravity)]
    public void An_entry_of_an_older_install_can_still_be_removed(string tool)
    {
        using var rig = new McpRig(tool);
        rig.Write("{\"a\": 1}");
        rig.Connector().Connect();
        rig.Port = 30000;
        rig.SetToken(McpRig.OtherToken);

        Assert.Equal(ConfigOutcome.Changed, rig.Connector().Disconnect().Outcome);

        Assert.Equal("{\"a\": 1}", rig.Text);
    }

    [Theory]
    [InlineData(McpRig.Claude, "")]
    [InlineData(McpRig.Claude, "{")]
    [InlineData(McpRig.Claude, "{} // note")]
    [InlineData(McpRig.Antigravity, "{\"mcpServers\": {},}")]
    [InlineData(McpRig.Claude, "[]")]
    [InlineData(
        McpRig.Antigravity,
        ""
        + "{\"mcpServers\": []}")]
    [InlineData(McpRig.Claude, "{\"mcpServers\": {}, \"mcpServers\": {}}")]
    [InlineData(McpRig.Antigravity, "{\"mcpServers\": {\"xiaohei-desktop-pet\": {}, \"xiaohei-desktop-pet\": {}}}")]
    [InlineData(McpRig.Claude, "{\"mcpServers\": {\"xiaohei-desktop-pet\": {\"type\": \"http\", \"url\": \"a\", \"url\": \"b\"}}}")]
    public void A_file_that_cannot_be_edited_safely_is_left_alone(string tool, string content)
    {
        using var rig = new McpRig(tool);
        rig.Write(content);
        byte[] before = rig.Bytes;

        Assert.Equal(ConnectorState.Unreadable, rig.Connector().Inspect().State);
        Assert.Contains(rig.Connector().Connect().Outcome, new[] { ConfigOutcome.Invalid, ConfigOutcome.UnexpectedShape });
        rig.Connector().Disconnect();

        Assert.Equal(before, rig.Bytes);
        Assert.Empty(rig.Backups());
    }

    [Theory]
    [InlineData(McpRig.Claude)]
    [InlineData(McpRig.Antigravity)]
    public void A_linked_file_is_edited_at_its_target(string tool)
    {
        using var rig = new McpRig(tool);
        string target = rig.Root.File("real.json");
        File.WriteAllText(target, "{}");
        McpConnector connector = rig.Connector(path => path == rig.ConfigPath ? target : null);

        Assert.Equal(ConfigOutcome.Changed, connector.Connect().Outcome);

        Assert.Contains(McpRig.Name, File.ReadAllText(target));
        Assert.False(File.Exists(rig.ConfigPath));
    }

    [Theory]
    [InlineData(McpRig.Claude)]
    [InlineData(McpRig.Antigravity)]
    public void With_no_token_to_be_had_nothing_is_written(string tool)
    {
        using var rig = new McpRig(tool);
        rig.Write("{}");
        Directory.Delete(rig.DataRoot, recursive: true);
        File.WriteAllText(rig.DataRoot, "a file where the folder should be");

        Assert.Equal(ConfigOutcome.Unavailable, rig.Connector().Connect().Outcome);

        Assert.Equal("{}", rig.Text);
    }

    [Theory]
    [InlineData(McpRig.Claude)]
    [InlineData(McpRig.Antigravity)]
    public void Looking_does_not_create_a_token(string tool)
    {
        using var rig = new McpRig(tool);
        Directory.Delete(rig.DataRoot, recursive: true);

        rig.Connector().Inspect();

        Assert.False(Directory.Exists(rig.DataRoot));
    }

    [Theory]
    [InlineData(McpRig.Claude)]
    [InlineData(McpRig.Antigravity)]
    public void The_snippet_is_the_entry_alone(string tool)
    {
        using var rig = new McpRig(tool);
        rig.Write("{\"secret\": \"x\"}");

        JsonNode snippet = JsonNode.Parse(rig.Connector().Snippet())!;

        Assert.Single(snippet.AsObject());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(rig.EntryText()), snippet["mcpServers"]![McpRig.Name]));
    }

    [Fact]
    public void A_disabled_entry_is_reported()
    {
        using var rig = new McpRig(McpRig.Antigravity);
        rig.Connector().Connect();
        rig.Write(rig.Text.Replace("\"headers\"", "\"disabled\": true, \"headers\""));

        Assert.True(rig.Connector().Inspect().HooksDisabled);
    }

    [Fact]
    public void Claude_is_not_found_just_because_the_home_folder_exists()
    {
        using var rig = new McpRig(McpRig.Claude);
        Directory.Delete(rig.ClaudeDirectory);

        Assert.Equal(ConnectorState.NotFound, rig.Connector().Inspect().State);
        Assert.Equal(ConfigOutcome.Unavailable, rig.Connector().Connect().Outcome);
        Assert.False(File.Exists(rig.ConfigPath));
    }

    [Theory]
    [InlineData(null, @"C:\u", @"C:\u", @"C:\u\.claude")]
    [InlineData("", @"C:\u", @"C:\u", @"C:\u\.claude")]
    [InlineData(@"D:\c", @"C:\u", @"D:\c", @"D:\c")]
    [InlineData("relative", @"C:\u", null, null)]
    public void The_claude_file_follows_CLAUDE_CONFIG_DIR(string? variable, string profile, string? home, string? data)
        => Assert.Equal((home, data), ClaudeCodeMcpConnector.DirectoriesFrom(variable, profile));

    [Fact]
    public void Hooks_and_MCP_leave_each_others_file_alone()
    {
        using var rig = new AntigravityRig();
        var mcp = new AntigravityMcpConnector(
            rig.ConfigDirectory, new[] { rig.Program }, rig.Root.File("data"), () => 27420, rig.Time);

        rig.Connector().Connect();
        byte[] hooks = rig.Bytes;
        mcp.Connect();
        byte[] servers = File.ReadAllBytes(mcp.ConfigPath!);
        Assert.Equal(hooks, rig.Bytes);

        rig.Connector().Disconnect();
        Assert.Equal(servers, File.ReadAllBytes(mcp.ConfigPath!));
    }
}
