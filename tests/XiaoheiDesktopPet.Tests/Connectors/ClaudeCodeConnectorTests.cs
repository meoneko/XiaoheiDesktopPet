using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Connectors;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class ClaudeCodeConnectorTests : IDisposable
{
    private const string Theirs = "{ \"type\": \"command\", \"command\": \"their-tool.exe\", \"args\": [\"--hook\"] }";

    private static readonly string[] EveryEvent =
    {
        "UserPromptSubmit", "PreToolUse", "PostToolUse", "PostToolUseFailure", "PermissionRequest", "PermissionDenied",
        "Stop", "StopFailure", "SessionEnd", "Interrupt"
    };

    private readonly ClaudeCodeRig _rig = new();

    public void Dispose() => _rig.Dispose();

    private static readonly string Plain = string.Join(
        "\n",
        "{",
        "  \"env\": { \"API_KEY\": \"k-123\", \"GREETING\": \"Xin chào \\u00e1\" },",
        "  \"hooks\": {",
        "    \"Stop\": [",
        "      {",
        "        \"hooks\": [",
        "          " + Theirs,
        "        ]",
        "      }",
        "    ],",
        "    \"Notification\": []",
        "  },",
        "  \"ratio\": 1.50e+3",
        "}",
        "");

    public static TheoryData<string, string> Styles() => new()
    {
        { "two spaces", Plain },
        { "four spaces", Plain.Replace("  ", "    ") },
        { "tabs", Plain.Replace("  ", "\t") },
        { "CRLF", Plain.Replace("\n", "\r\n") },
        { "byte order mark", "\uFEFF" + Plain.Replace("\n", "\r\n") },
        { "no newline at the end", Plain.TrimEnd('\n') },
        { "minified", "{\"b\":1,\"hooks\":{\"Stop\":[{\"hooks\":[" + Theirs + "]}]},\"a\":\"á\"}" },
        { "minified with a newline", "{\"model\":\"m\"}\n" },
        { "one line", "{ \"model\": \"m\" }\n" },
        { "no hooks yet", "{\n  \"model\": \"m\"\n}\n" },
        { "empty object", "{}" },
        { "empty object with a newline", "{}\n" },
        { "empty object over two lines", "{\n}\n" },
        { "empty object with a space", "{ }" },
        { "empty hooks", "{\n  \"hooks\": {}\n}\n" },
        { "empty event", "{\n  \"hooks\": {\n    \"Stop\": []\n  }\n}\n" },
        { "indented past what can be written", "{\n" + new string(' ', 200) + "\"a\": 1\n}\n" },
        { "line ends the other way round", "{\n\r  \"a\": 1\n\r}" },
        { "duplicate keys elsewhere", "{\n  \"env\": { \"a\": \"1\", \"a\": \"2\" }\n}\n" },
        { "escaped hooks name", "{\n  \"ho\\u006fks\": {\n    \"Stop\": []\n  }\n}\n" }
    };

    private static IEnumerable<string> OwnCommands(JsonObject document, string eventName)
        => ((document["hooks"]?[eventName] as JsonArray) ?? new JsonArray())
            .SelectMany(group => group!["hooks"]!.AsArray())
            .Where(hook => (string?)hook!["args"]?.AsArray().LastOrDefault() == "claude-code")
            .Select(hook => (string)hook!["command"]!);

    [Theory]
    [MemberData(nameof(Styles))]
    public void Connecting_then_disconnecting_gives_back_the_same_bytes(string style, string original)
    {
        _rig.Write(original);
        byte[] before = _rig.Bytes;

        Assert.Equal(ConfigOutcome.Changed, _rig.Connector().Connect().Outcome);
        Assert.Equal(before, File.ReadAllBytes(Assert.Single(_rig.Backups())));
        Assert.All(EveryEvent, name => Assert.Equal(_rig.Exe, Assert.Single(OwnCommands(_rig.Document, name))));
        Assert.Equal(ConnectorState.Connected, _rig.Connector().Inspect().State);
        Assert.Equal(before.Take(3).SequenceEqual(Encoding.UTF8.Preamble.ToArray()), _rig.Text[0] == '\uFEFF');

        Assert.Equal(ConfigOutcome.Changed, _rig.Connector().Disconnect().Outcome);
        Assert.True(before.SequenceEqual(_rig.Bytes), $"{style}:\n{_rig.Text}");
    }

    [Theory]
    [InlineData("two spaces")]
    [InlineData("four spaces")]
    [InlineData("tabs")]
    [InlineData("CRLF")]
    [InlineData("byte order mark")]
    [InlineData("no newline at the end")]
    [InlineData("minified")]
    [InlineData("minified with a newline")]
    [InlineData("one line")]
    [InlineData("no hooks yet")]
    [InlineData("empty object")]
    [InlineData("duplicate keys elsewhere")]
    public void Without_the_backup_our_entries_still_come_out_without_a_trace(string style)
    {
        string original = (string)Styles().Single(row => (string)row[0] == style)[1];
        _rig.Write(original);
        byte[] before = _rig.Bytes;
        _rig.Connector().Connect();
        Array.ForEach(_rig.Backups(), File.Delete);

        _rig.Connector().Disconnect();

        Assert.True(before.SequenceEqual(_rig.Bytes), $"{style}:\n{_rig.Text}");
    }

    [Fact]
    public void The_entries_follow_the_files_own_indentation_and_line_ends()
    {
        _rig.Write("{\r\n\t\"model\": \"m\"\r\n}\r\n");

        _rig.Connector().Connect();

        string text = _rig.Text;
        Assert.StartsWith("{\r\n\t\"model\": \"m\",\r\n\t\"hooks\": {\r\n\t\t\"UserPromptSubmit\": [\r\n\t\t\t{", text);
        Assert.EndsWith("\r\n}\r\n", text);
        Assert.DoesNotContain("\n", text.Replace("\r\n", string.Empty));
    }

    [Fact]
    public void Nothing_of_the_users_is_rewritten()
    {
        _rig.Write(Plain);

        _rig.Connector().Connect();

        string[] connected = _rig.Text.Split('\n');
        int at = 0;
        foreach (string line in Plain.Split('\n'))
        {
            // Every original line is still there, in order; at most a comma was added after it.
            at = Array.FindIndex(connected, at, other => (other == line) || (other == line + ",")) + 1;
            Assert.True(at > 0, $"missing: {line}");
        }
    }

    [Fact]
    public void The_entry_is_the_program_its_arguments_and_a_timeout_and_nothing_else()
    {
        _rig.Connector().Connect();

        JsonNode entry = _rig.Document["hooks"]!["Stop"]![0]!["hooks"]![0]!;
        var expected = new JsonObject
        {
            ["type"] = "command",
            ["command"] = _rig.Exe,
            ["args"] = new JsonArray("--hook", "--source", "claude-code"),
            ["timeout"] = 5
        };
        Assert.True(JsonNode.DeepEquals(expected, entry), entry.ToJsonString());
        Assert.Equal(EveryEvent, _rig.Document["hooks"]!.AsObject().Select(member => member.Key));
    }

    [Theory]
    [InlineData(@"C:\Tệp của tôi\Mèo & bạn 100% 'mới' (1)\XiaoheiDesktopPet.exe")]
    [InlineData(@"\\server\share name\pet\XiaoheiDesktopPet.exe")]
    public void The_path_is_written_as_it_is(string exe)
    {
        _rig.Exe = exe;

        _rig.Connector().Connect();

        Assert.All(EveryEvent, name => Assert.Equal(exe, Assert.Single(OwnCommands(_rig.Document, name))));
        Assert.Contains(exe.Replace(@"\", @"\\"), _rig.Text);
        Assert.Equal(ConnectorState.Connected, _rig.Connector().Inspect().State);
    }

    [Fact]
    public void Connecting_twice_changes_nothing_and_makes_no_second_backup()
    {
        _rig.Write(Plain);
        _rig.Connector().Connect();
        byte[] connected = _rig.Bytes;
        DateTime written = File.GetLastWriteTimeUtc(_rig.ConfigPath);

        ConfigWrite again = _rig.Connector().Connect();

        Assert.Equal(ConfigOutcome.Unchanged, again.Outcome);
        Assert.Equal(connected, _rig.Bytes);
        Assert.Equal(written, File.GetLastWriteTimeUtc(_rig.ConfigPath));
        Assert.Single(_rig.Backups());
    }

    [Fact]
    public void Disconnecting_without_entries_changes_nothing()
    {
        _rig.Write(Plain);

        Assert.Equal(ConfigOutcome.Unchanged, _rig.Connector().Disconnect().Outcome);

        Assert.Equal(new[] { "settings.json" }, _rig.Files());
    }

    [Fact]
    public void What_the_user_added_since_connecting_stays()
    {
        _rig.Write(Plain);
        _rig.Connector().Connect();
        _rig.Write(_rig.Text.Replace("\"env\"", "\"model\": \"new\",\n  \"env\""));
        JsonObject edited = _rig.Document;
        edited["hooks"]!["Stop"]!.AsArray().Add(JsonNode.Parse($"{{\"hooks\":[{Theirs}]}}"));
        _rig.Write(edited.ToJsonString(new() { WriteIndented = true }));

        _rig.Connector().Disconnect();

        JsonObject left = _rig.Document;
        Assert.Equal("new", (string?)left["model"]);
        Assert.Equal(2, left["hooks"]!["Stop"]!.AsArray().Count);
        Assert.Equal(new[] { "Stop", "Notification" }, left["hooks"]!.AsObject().Select(member => member.Key));
        Assert.DoesNotContain("XiaoheiDesktopPet", _rig.Text);
    }

    [Theory]
    [InlineData("{\n  \"hooks\": {},\n  \"model\": \"a\"\n}\n")]
    [InlineData("{\n  \"hooks\": {\n    \"Stop\": [],\n    \"PreToolUse\": []\n  },\n  \"model\": \"a\"\n}\n")]
    [InlineData("{\n  \"hooks\": {\n    \"Stop\": []\n  },\n  \"model\": \"a\"\n}\n")]
    public void Empty_containers_the_user_had_stay_even_after_an_edit(string original)
    {
        _rig.Write(original);
        _rig.Connector().Connect();
        _rig.Write(_rig.Text.Replace("\"model\": \"a\"", "\"model\": \"b\""));

        _rig.Connector().Disconnect();

        Assert.Equal(original.Replace("\"model\": \"a\"", "\"model\": \"b\""), _rig.Text);
    }

    [Fact]
    public void A_file_the_user_had_is_not_taken_away_when_only_our_entries_are_left_in_it()
    {
        _rig.Write("{\n  \"model\": \"a\"\n}\n");
        _rig.Connector().Connect();
        _rig.Write(_rig.Connector().Snippet());

        _rig.Connector().Disconnect();

        Assert.Equal("{}\n", _rig.Text);
    }

    [Fact]
    public void Disconnecting_never_takes_away_the_file_behind_a_link()
    {
        string real = _rig.Root.File("real.json");
        File.WriteAllText(real, _rig.Connector().Snippet());
        var connector = new ClaudeCodeConnector(
            _rig.ConfigDirectory, _rig.Exe, _rig.InstallDirectory, _rig.Time, _ => real);

        Assert.Equal(ConfigOutcome.Changed, connector.Disconnect().Outcome);

        Assert.Equal("{}\n", File.ReadAllText(real));
    }

    [Fact]
    public void A_link_to_nothing_is_not_called_unconnected()
    {
        var connector = new ClaudeCodeConnector(
            _rig.ConfigDirectory, _rig.Exe, _rig.InstallDirectory, _rig.Time, _ => _rig.Root.File("gone.json"));

        Assert.Equal(ConnectorState.Unreadable, connector.Inspect().State);
    }

    [Fact]
    public void Our_hook_moved_into_the_users_own_group_leaves_theirs_behind()
    {
        _rig.Write("{}");
        _rig.Connector().Connect();
        JsonObject merged = _rig.Document;
        JsonArray group = merged["hooks"]!["Stop"]![0]!["hooks"]!.AsArray();
        group.Insert(0, JsonNode.Parse(Theirs));
        group.Add(JsonNode.Parse(Theirs));
        _rig.Write(merged.ToJsonString(new() { WriteIndented = true }));

        _rig.Connector().Disconnect();

        JsonArray left = _rig.Document["hooks"]!["Stop"]![0]!["hooks"]!.AsArray();
        Assert.Equal(2, left.Count);
        Assert.All(left, hook => Assert.Equal("their-tool.exe", (string?)hook!["command"]));
    }

    [Theory]
    [InlineData(@"C:\tools\other.exe", "[\"--hook\", \"--source\", \"claude-code\"]")]
    [InlineData(@"C:\old\XiaoheiDesktopPet.exe", "[\"--hook\", \"--source\", \"codex\"]")]
    [InlineData(@"C:\old\XiaoheiDesktopPet.exe", "[\"--serve\"]")]
    [InlineData(@"C:\old\XiaoheiDesktopPet.exe", "\"--hook\"")]
    public void Another_hook_is_never_taken_for_ours(string command, string args)
    {
        var program = JsonValue.Create(command).ToJsonString();
        _rig.Write(
            $"{{\"hooks\":{{\"Stop\":[{{\"hooks\":[{{\"type\":\"command\",\"command\":{program},\"args\":{args}}}]}}]}}}}");
        byte[] before = _rig.Bytes;

        Assert.False(_rig.Connector().Inspect().HasOwnEntries);
        Assert.Equal(ConfigOutcome.Unchanged, _rig.Connector().Disconnect().Outcome);
        Assert.Equal(before, _rig.Bytes);
    }

    [Fact]
    public void A_pet_in_another_folder_is_named_and_repaired_keeping_the_users_timeout()
    {
        _rig.Write(Plain);
        _rig.Connector().Connect();
        string old = _rig.Exe;
        _rig.Write(_rig.Text.Replace("\"timeout\": 5", "\"timeout\": 9"));
        _rig.Exe = _rig.Root.File(Path.Combine("moved", "XiaoheiDesktopPet.exe"));

        ConnectorSnapshot found = _rig.Connector().Inspect();
        Assert.Equal(ConnectorState.OtherFolder, found.State);
        Assert.Equal(old, found.OtherExe);
        Assert.True(found.HasOwnEntries);

        Assert.Equal(ConfigOutcome.Changed, _rig.Connector().Connect().Outcome);

        Assert.Equal(ConnectorState.Connected, _rig.Connector().Inspect().State);
        Assert.All(EveryEvent, name => Assert.Equal(_rig.Exe, Assert.Single(OwnCommands(_rig.Document, name))));
        Assert.Equal(EveryEvent.Length, _rig.Text.Split("\"timeout\": 9").Length - 1);
    }

    [Fact]
    public void Disconnecting_after_a_repair_does_not_bring_the_old_entries_back()
    {
        _rig.Write(Plain);
        byte[] before = _rig.Bytes;
        _rig.Connector().Connect();
        _rig.Exe = _rig.Root.File(Path.Combine("moved", "XiaoheiDesktopPet.exe"));
        _rig.Connector().Connect();

        _rig.Connector().Disconnect();

        Assert.DoesNotContain("XiaoheiDesktopPet", _rig.Text);
        Assert.Equal(before, _rig.Bytes);
    }

    [Fact]
    public void The_same_folder_in_another_letter_case_is_still_this_pet()
    {
        _rig.Connector().Connect();
        _rig.Exe = _rig.Exe.ToUpperInvariant().Replace("XIAOHEIDESKTOPPET.EXE", "XiaoheiDesktopPet.exe");

        Assert.Equal(ConnectorState.Connected, _rig.Connector().Inspect().State);
    }

    [Fact]
    public void The_snippet_pasted_by_hand_counts_as_connected_and_comes_out_again()
    {
        string snippet = _rig.Connector().Snippet();
        JsonObject pasted = JsonNode.Parse(snippet)!.AsObject();
        pasted["model"] = "m";
        _rig.Write(pasted.ToJsonString());

        Assert.Equal(ConnectorState.Connected, _rig.Connector().Inspect().State);
        _rig.Connector().Disconnect();

        Assert.Equal("{\"model\":\"m\"}", _rig.Text);
    }

    [Fact]
    public void The_snippet_is_what_connecting_writes_into_an_empty_place()
    {
        string snippet = _rig.Connector().Snippet();

        _rig.Connector().Connect();

        Assert.Equal(_rig.Text, snippet);
    }

    [Fact]
    public void A_missing_event_is_not_connected_but_can_be_disconnected()
    {
        _rig.Connector().Connect();
        JsonObject partial = _rig.Document;
        partial["hooks"]!.AsObject().Remove("Stop");
        _rig.Write(partial.ToJsonString());

        ConnectorSnapshot found = _rig.Connector().Inspect();

        Assert.Equal(ConnectorState.NotConnected, found.State);
        Assert.True(found.HasOwnEntries);
    }
}
