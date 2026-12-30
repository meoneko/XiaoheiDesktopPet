using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Connectors;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class AntigravityConnectorTests : IDisposable
{
    private const string Group = "xiaohei-desktop-pet";

    // The only events whose answer, as documented, cannot approve or deny anything. Nothing else may be added
    // without reading what an empty answer means there.
    private static readonly string[] AllowedEvents = { "PreInvocation", "PostToolUse", "Stop" };

    private const string Theirs =
        "{ \"PreToolUse\": [ { \"matcher\": \"run_command\", \"hooks\": [ { \"command\": \"their-guard.exe\" } ] } ], "
        + "\"Stop\": [ { \"type\": \"command\", \"command\": \"their-tool.exe --hook\" } ] }";

    private static readonly string Plain = string.Join(
        "\n",
        "{",
        "  \"guard\": " + Theirs + ",",
        "  \"ghi chú\": { \"enabled\": false, \"Stop\": [] },",
        "  \"$schema\": \"Xin chào \\u00e1\",",
        "  \"ratio\": 1.50e+3",
        "}",
        "");

    private readonly AntigravityRig _rig = new();

    public void Dispose() => _rig.Dispose();

    public static TheoryData<string, string> Styles() => new()
    {
        { "two spaces", Plain },
        { "four spaces", Plain.Replace("  ", "    ") },
        { "tabs", Plain.Replace("  ", "\t") },
        { "CRLF", Plain.Replace("\n", "\r\n") },
        { "byte order mark", "\uFEFF" + Plain.Replace("\n", "\r\n") },
        { "no newline at the end", Plain.TrimEnd('\n') },
        { "minified", "{\"guard\":" + Theirs + ",\"a\":\"á\"}" },
        { "empty object", "{}" },
        { "empty object with a newline", "{}\n" },
        { "empty object over two lines", "{\n}\n" },
        { "a group of ours left empty by the user", "{\n  \"xiaohei-desktop-pet\": {}\n}\n" }
    };

    // Every command the pet put in the file, with the event it stands under.
    private static IEnumerable<(string Group, string Event, JsonObject Hook)> Own(JsonObject document)
    {
        foreach ((string group, JsonNode? events) in document)
        {
            foreach ((string name, JsonNode? items) in events as JsonObject ?? new JsonObject())
            {
                foreach (JsonNode? item in items as JsonArray ?? new JsonArray())
                {
                    foreach (JsonNode? hook in item!["hooks"] as JsonArray ?? new JsonArray(item.DeepClone()))
                    {
                        if (((string?)hook!["command"])?.Contains("--source antigravity") == true)
                        {
                            yield return (group, name, hook.AsObject());
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void Connecting_writes_a_group_of_our_own_and_nothing_on_an_event_that_can_decide()
    {
        _rig.Write(Plain);

        Assert.Equal(ConfigOutcome.Changed, _rig.Connector().Connect().Outcome);

        (string Group, string Event, JsonObject Hook)[] own = Own(_rig.Document).ToArray();
        Assert.Equal(AllowedEvents, own.Select(entry => entry.Event));
        Assert.All(own, entry =>
        {
            Assert.Equal(Group, entry.Group);
            Assert.Equal("command", (string?)entry.Hook["type"]);
            Assert.Equal(_rig.Command(entry.Event), (string?)entry.Hook["command"]);
            Assert.Equal(5, (int?)entry.Hook["timeout"]);
        });
        JsonObject ours = _rig.Document[Group]!.AsObject();
        Assert.Equal(AllowedEvents, ours.Select(member => member.Key));
        // Tool events are wrapped in a matcher, the others are not.
        Assert.Equal("*", (string?)ours["PostToolUse"]![0]!["matcher"]);
        Assert.Null(ours["Stop"]![0]!["matcher"]);
    }

    [Fact]
    public void The_snippet_holds_the_same_allowed_events_and_no_token()
    {
        JsonObject snippet = JsonNode.Parse(_rig.Connector().Snippet())!.AsObject();

        Assert.Equal(AllowedEvents, Own(snippet).Select(entry => entry.Event));
        Assert.Equal(AllowedEvents, snippet[Group]!.AsObject().Select(member => member.Key));
        Assert.DoesNotContain("token", _rig.Connector().Snippet(), StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(_rig.ConfigPath));
    }

    [Theory]
    [MemberData(nameof(Styles))]
    public void Connecting_then_disconnecting_gives_back_the_same_bytes(string style, string original)
    {
        _rig.Write(original);
        byte[] before = _rig.Bytes;

        Assert.Equal(ConfigOutcome.Changed, _rig.Connector().Connect().Outcome);
        Assert.Equal(AllowedEvents, Own(_rig.Document).Select(entry => entry.Event));
        Assert.Equal(ConfigOutcome.Changed, _rig.Connector().Disconnect().Outcome);

        Assert.True(before.AsSpan().SequenceEqual(_rig.Bytes), $"{style}: {_rig.Text}");
    }

    [Fact]
    public void Connecting_twice_changes_nothing_and_makes_one_backup()
    {
        _rig.Write(Plain);
        _rig.Connector().Connect();
        byte[] connected = _rig.Bytes;

        Assert.Equal(ConfigOutcome.Unchanged, _rig.Connector().Connect().Outcome);

        Assert.Equal(connected, _rig.Bytes);
        Assert.Single(_rig.Backups());
    }

    [Fact]
    public void A_file_connecting_created_is_taken_away_again()
    {
        _rig.Connector().Connect();

        _rig.Connector().Disconnect();

        Assert.False(File.Exists(_rig.ConfigPath));
        Assert.Single(_rig.Backups());
    }

    [Fact]
    public void What_the_user_changed_since_stays_and_only_our_entries_go()
    {
        _rig.Write(Plain);
        _rig.Connector().Connect();
        JsonObject edited = _rig.Document;
        edited["added later"] = new JsonObject { ["Stop"] = new JsonArray() };
        edited[Group]!["enabled"] = false;
        edited[Group]!["PostToolUse"]![0]!["hooks"]!.AsArray().Add(
            new JsonObject { ["command"] = "their-logger.exe" });
        _rig.Write(edited.ToJsonString());

        _rig.Connector().Disconnect();

        JsonObject left = _rig.Document;
        Assert.Empty(Own(left));
        Assert.NotNull(left["added later"]);
        Assert.Equal("their-logger.exe", (string?)left[Group]!["PostToolUse"]![0]!["hooks"]![0]!["command"]);
        Assert.False((bool)left[Group]!["enabled"]!);
        Assert.Null(left[Group]!["Stop"]);
        Assert.Contains("their-guard.exe", _rig.Text);
    }

    [Fact]
    public void A_group_of_the_same_name_that_is_not_ours_is_left_alone()
    {
        string original = "{\n  \"xiaohei-desktop-pet\": { \"Stop\": [ { \"command\": \"their-tool.exe\" } ] }\n}\n";
        _rig.Write(original);

        _rig.Connector().Connect();

        Assert.Equal(AllowedEvents, Own(_rig.Document).Select(entry => entry.Event));
        Assert.All(Own(_rig.Document), entry => Assert.Equal(Group + "-2", entry.Group));
        Assert.Single(_rig.Document[Group]!["Stop"]!.AsArray());
        _rig.Connector().Disconnect();
        Assert.Equal(original, _rig.Text);
    }

    [Theory]
    // Another program with our arguments, our program with another tool's, and our words inside a longer line.
    [InlineData("other.exe --hook --source antigravity --event Stop")]
    [InlineData("XiaoheiDesktopPet.exe --hook --source claude-code --event Stop")]
    [InlineData("XiaoheiDesktopPet.exe --hook --source antigravity --event Stop && del x")]
    [InlineData("cmd /c XiaoheiDesktopPet.exe --hook --source antigravity --event Stop")]
    [InlineData("@\"C:\\x\\other.exe\" --hook --source antigravity --event Stop")]
    [InlineData("XiaoheiDesktopPet.exe --hook --source antigravity")]
    // The user's own program chained in front, which a repair would cut off.
    [InlineData(@"C:\me\log.exe&C:\p\XiaoheiDesktopPet.exe --hook --source antigravity --event Stop")]
    [InlineData(@"log.cmd>C:\p\XiaoheiDesktopPet.exe --hook --source antigravity --event Stop")]
    [InlineData("\"del x & C:\\p\\XiaoheiDesktopPet.exe\" --hook --source antigravity --event Stop")]
    public void A_hook_that_only_looks_like_ours_is_never_touched(string command)
    {
        var theirs = new JsonObject
        {
            ["other"] = new JsonObject { ["Stop"] = new JsonArray(new JsonObject { ["command"] = command }) }
        };
        _rig.Write(theirs.ToJsonString());

        Assert.False(_rig.Connector().Inspect().HasOwnEntries);
        Assert.Equal(ConfigOutcome.Unchanged, _rig.Connector().Disconnect().Outcome);
        _rig.Connector().Connect();
        _rig.Connector().Disconnect();

        Assert.Equal(theirs.ToJsonString(), _rig.Text);
    }

    [Fact]
    public void After_the_pet_moved_its_hooks_are_found_and_repaired()
    {
        _rig.Write(Plain);
        _rig.Connector().Connect();
        _rig.Exe = _rig.Root.File(Path.Combine("moved", "XiaoheiDesktopPet.exe"));

        ConnectorSnapshot found = _rig.Connector().Inspect();
        Assert.Equal(ConnectorState.OtherFolder, found.State);
        Assert.EndsWith(Path.Combine("pet folder", "XiaoheiDesktopPet.exe"), found.OtherExe);
        Assert.Equal(ConfigOutcome.Changed, _rig.Connector().Connect().Outcome);

        Assert.Equal(ConnectorState.Connected, _rig.Connector().Inspect().State);
        Assert.All(Own(_rig.Document), entry => Assert.Equal(_rig.Command(entry.Event), (string?)entry.Hook["command"]));
        _rig.Connector().Disconnect();
        Assert.Equal(Plain, _rig.Text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{ }")]
    [InlineData("{\n}\n")]
    public void Disconnecting_from_a_moved_pet_still_gives_back_what_was_there(string? original)
    {
        if (original != null)
        {
            _rig.Write(original);
        }

        _rig.Connector().Connect();
        _rig.Exe = _rig.Root.File(Path.Combine("moved", "XiaoheiDesktopPet.exe"));

        Assert.Equal(ConfigOutcome.Changed, _rig.Connector().Disconnect().Outcome);

        Assert.Equal(original, File.Exists(_rig.ConfigPath) ? _rig.Text : null);
    }

    [Fact]
    public void A_group_of_ours_the_user_broke_can_still_be_disconnected()
    {
        _rig.Write("{}");
        _rig.Connector().Connect();
        JsonObject edited = _rig.Document;
        edited[Group]!["Stop"] = new JsonObject();
        _rig.Write(edited.ToJsonString());

        Assert.Equal(ConfigOutcome.Changed, _rig.Connector().Disconnect().Outcome);

        Assert.Empty(Own(_rig.Document));
    }

    [Fact]
    public void Without_a_program_path_nothing_loops_or_is_written()
    {
        _rig.Exe = string.Empty;

        Assert.Equal(ConnectorState.NotConnected, _rig.Connector().Inspect().State);
        Assert.Equal("{}\n", _rig.Connector().Snippet());
        Assert.Equal(ConfigOutcome.Unsupported, _rig.Connector().Connect().Outcome);
    }

    [Fact]
    public void An_event_the_user_removed_is_put_back_into_our_group()
    {
        _rig.Connector().Connect();
        JsonObject edited = _rig.Document;
        edited[Group]!.AsObject().Remove("Stop");
        _rig.Write(edited.ToJsonString());
        Assert.Equal(ConnectorState.NotConnected, _rig.Connector().Inspect().State);
        Assert.True(_rig.Connector().Inspect().HasOwnEntries);

        _rig.Connector().Connect();

        Assert.Equal(ConnectorState.Connected, _rig.Connector().Inspect().State);
        Assert.Single(_rig.Document);
        Assert.Equal(AllowedEvents, Own(_rig.Document).Select(entry => entry.Event));
    }

    [Fact]
    public void Hooks_switched_off_by_the_user_are_said_and_left_off()
    {
        _rig.Connector().Connect();
        JsonObject edited = _rig.Document;
        edited[Group]!["enabled"] = false;
        _rig.Write(edited.ToJsonString());

        ConnectorSnapshot found = _rig.Connector().Inspect();

        Assert.Equal(ConnectorState.Connected, found.State);
        Assert.True(found.HooksDisabled);
        Assert.Equal(ConfigOutcome.Unchanged, _rig.Connector().Connect().Outcome);
    }

    [Theory]
    [InlineData("{ // mine\n}", ConfigOutcome.Invalid)]
    [InlineData("{ \"a\": 1, }", ConfigOutcome.Invalid)]
    [InlineData("", ConfigOutcome.Invalid)]
    [InlineData("[]", ConfigOutcome.UnexpectedShape)]
    [InlineData("\"hooks\"", ConfigOutcome.UnexpectedShape)]
    [InlineData("{ \"a\": {}, \"a\": {} }", ConfigOutcome.UnexpectedShape)]
    [InlineData("{ \"a\": { \"Stop\": [], \"Stop\": [] } }", ConfigOutcome.UnexpectedShape)]
    // Removing this handler as ours would take the user's first command with it.
    [InlineData(
        "{ \"a\": { \"Stop\": [ { \"command\": \"user.exe\", "
        + "\"command\": \"C:\\\\p\\\\XiaoheiDesktopPet.exe --hook --source antigravity --event Stop\" } ] } }",
        ConfigOutcome.UnexpectedShape)]
    public void A_file_it_cannot_read_safely_is_left_as_it_is(string original, ConfigOutcome expected)
    {
        _rig.Write(original);

        Assert.Equal(expected, _rig.Connector().Connect().Outcome);
        Assert.Equal(expected, _rig.Connector().Inspect().Problem);
        _rig.Connector().Disconnect();

        Assert.Equal(original, _rig.Text);
        Assert.Equal(new[] { "hooks.json" }, _rig.Files());
    }

    [Fact]
    public void A_read_only_file_is_left_as_it_is()
    {
        _rig.Write("{}");
        File.SetAttributes(_rig.ConfigPath, FileAttributes.ReadOnly);

        Assert.Equal(ConfigOutcome.ReadOnly, _rig.Connector().Connect().Outcome);

        Assert.Equal("{}", _rig.Text);
    }

    [Theory]
    [InlineData(@"C:\Tools\Pet\XiaoheiDesktopPet.exe", false)]
    [InlineData(@"C:\Công_cụ\Mèo-1.0~x\XiaoheiDesktopPet.exe", false)]
    [InlineData(@"C:\Program Files\Pet\XiaoheiDesktopPet.exe", true)]
    [InlineData(@"C:\a&b\XiaoheiDesktopPet.exe", true)]
    [InlineData(@"C:\x(86)\XiaoheiDesktopPet.exe", true)]
    [InlineData(@"C:\c^d\XiaoheiDesktopPet.exe", true)]
    [InlineData(@"C:\i,j;k=l\XiaoheiDesktopPet.exe", true)]
    public void The_command_is_quoted_only_when_the_path_needs_it(string exe, bool isQuoted)
    {
        _rig.Exe = exe;

        _rig.Connector().Connect();

        string program = isQuoted ? $"@\"{exe}\"" : exe;
        Assert.Equal(
            $"{program} --hook --source antigravity --event Stop",
            (string?)_rig.Document[Group]!["Stop"]![0]!["command"]);
        Assert.Equal(isQuoted, _rig.Connector().Inspect().HasQuotedPath);
        Assert.Equal(ConnectorState.Connected, _rig.Connector().Inspect().State);
    }

    [Theory]
    [InlineData(@"C:\100%\XiaoheiDesktopPet.exe")]
    [InlineData(@"C:\%TEMP%\XiaoheiDesktopPet.exe")]
    [InlineData(@"C:\hey!\XiaoheiDesktopPet.exe")]
    public void A_path_cmd_could_turn_into_another_one_is_refused(string exe)
    {
        _rig.Exe = exe;
        _rig.Write("{}");

        ConnectorSnapshot found = _rig.Connector().Inspect();

        Assert.False(found.CanBeCommand);
        Assert.True(found.HasUnsafePath);
        Assert.Equal(ConfigOutcome.Unsupported, _rig.Connector().Connect().Outcome);
        Assert.Equal("{}", _rig.Text);
    }

    [Fact]
    public void Run_through_the_dotnet_host_nothing_is_installed()
    {
        _rig.Exe = @"C:\dotnet\dotnet.exe";

        Assert.Equal(ConfigOutcome.Unsupported, _rig.Connector().Connect().Outcome);
        Assert.False(_rig.Connector().Inspect().HasUnsafePath);
        Assert.False(File.Exists(_rig.ConfigPath));
    }

    [Fact]
    public void Without_antigravity_the_row_says_so_and_nothing_is_created()
    {
        _rig.Uninstall();

        Assert.Equal(ConnectorState.NotFound, _rig.Connector().Inspect().State);
        Assert.Equal(ConfigOutcome.Unavailable, _rig.Connector().Connect().Outcome);
        Assert.False(Directory.Exists(_rig.ConfigDirectory));
    }

    [Fact]
    public void An_installed_program_is_enough_to_connect_before_its_config_folder_exists()
    {
        Directory.Delete(_rig.ConfigDirectory);

        Assert.Equal(ConnectorState.NotConnected, _rig.Connector().Inspect().State);
        Assert.Equal(ConfigOutcome.Changed, _rig.Connector().Connect().Outcome);
    }

    [Fact]
    public void A_profile_that_is_not_a_full_path_gives_no_config_file()
    {
        Assert.Null(AntigravityConnector.ConfigDirectoryFrom(string.Empty));
        Assert.Null(AntigravityConnector.ConfigDirectoryFrom("profile"));
        Assert.Equal(@"C:\Home\.gemini\config", AntigravityConnector.ConfigDirectoryFrom(@"C:\Home"));
    }
}
