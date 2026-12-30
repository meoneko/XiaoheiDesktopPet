using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

[Collection(CompanionSockets.Name)]
public sealed class McpToolTests : IDisposable
{
    private readonly CompanionHubRig _rig = CompanionHubRig.Started();

    public void Dispose() => _rig.Dispose();

    private CompanionNote? Note => _rig.Hub.Cues.Note;

    public static TheoryData<string, string> BadArguments => new()
    {
        { "set_mood", "{}" },
        { "set_mood", "{\"mood\":\"jump\"}" },
        { "set_mood", "{\"mood\":\"Happy\"}" },
        { "set_mood", "{\"mood\":1}" },
        { "set_mood", "{\"mood\":\"happy\",\"seconds\":999}" },
        { "show_note", "{}" },
        { "show_note", "{\"text\":5}" },
        { "show_note", "{\"text\":null}" },
        { "show_note", "{\"text\":\"\"}" },
        { "show_note", "{\"text\":\"  \\n\\t \"}" },
        { "show_note", "{\"text\":\"\\u200B\\u202E\"}" },
        { "show_note", "{\"text\":\"a\",\"kind\":\"alert\"}" },
        { "show_note", "{\"text\":\"a\",\"kind\":2}" },
        { "show_note", "{\"text\":\"a\",\"sound\":true}" }
    };

    [Theory]
    [MemberData(nameof(BadArguments))]
    public void Anything_outside_the_arguments_is_refused_with_a_reason(string tool, string arguments)
    {
        var parameters = new JsonObject { ["name"] = tool, ["arguments"] = JsonNode.Parse(arguments) };

        McpAnswer answer = _rig.SendModern("tools/call", parameters);

        Assert.Equal(200, answer.Status);
        Assert.True(answer.IsToolError);
        Assert.Contains(tool == "set_mood" ? "happy, love, celebrate, sad, angry, surprised, sleepy" : "note", answer.Text);
        Assert.Null(Note);
    }

    [Fact]
    public void A_call_with_no_arguments_at_all_is_refused_with_a_reason()
    {
        McpAnswer answer = _rig.SendModern("tools/call", new JsonObject { ["name"] = "set_mood" });

        Assert.True(answer.IsToolError);
    }

    [Theory]
    [InlineData("{\"name\":\"drop_table\"}", "tools/call", "drop_table")]
    [InlineData("{\"name\":\"set_mood\",\"arguments\":\"happy\"}", "tools/call", "set_mood")]
    [InlineData("{}", "tools/call", null)]
    public void A_call_that_is_not_one_of_the_tools_is_a_protocol_error(string parameters, string method, string? name)
    {
        McpAnswer answer = _rig.Post(
            McpWire.ModernBody(method, JsonNode.Parse(parameters)!.AsObject()), McpWire.ModernHeaders(method, name));

        Assert.Equal(-32602, answer.ErrorCode);
        Assert.DoesNotContain("drop_table", answer.Body);
    }

    [Fact]
    public void A_new_note_replaces_the_old_one_and_it_leaves_by_itself()
    {
        _rig.Note("một");
        _rig.Now += CompanionCues.MinIntervalSeconds;
        _rig.Note("hai");
        _rig.Now += CompanionCues.NoteSeconds - 0.1;
        _rig.Hub.Expire();

        Assert.Equal("hai", Note?.Text);
        _rig.Now += 0.1;
        _rig.Hub.Expire();
        Assert.Null(Note);
    }

    [Fact]
    public void A_note_is_a_message_unless_it_says_it_is_a_milestone()
    {
        _rig.Note("một");
        Assert.False(Note!.IsMilestone);
        _rig.Now += CompanionCues.MinIntervalSeconds;

        _rig.SendModern("tools/call", McpWire.Call("show_note", ("text", "Phát hành"), ("kind", "milestone")));

        Assert.True(Note!.IsMilestone);
    }

    [Fact]
    public void Too_soon_after_the_last_one_nothing_changes_and_the_answer_says_so()
    {
        _rig.Note("một");
        _rig.Mood();
        _rig.Now += CompanionCues.MinIntervalSeconds - 0.1;

        McpAnswer note = _rig.Note("hai");
        McpAnswer mood = _rig.Mood();

        Assert.True(note.IsToolError);
        Assert.True(mood.IsToolError);
        Assert.Contains("too soon", note.Text);
        Assert.Equal("một", Note?.Text);
    }

    [Fact]
    public void While_the_pet_is_hidden_the_answer_says_so_and_nothing_comes_later()
    {
        _rig.Note("trước khi ẩn");
        _rig.IsPetHidden = true;
        _rig.Now += CompanionCues.MinIntervalSeconds;

        McpAnswer note = _rig.Note("lúc ẩn");
        McpAnswer mood = _rig.Mood();
        _rig.IsPetHidden = false;

        foreach (McpAnswer answer in new[] { note, mood })
        {
            Assert.False(answer.IsToolError);
            Assert.Contains("hidden", answer.Text);
        }

        Assert.Null(Note);
    }

    [Fact]
    public void Turning_the_server_off_takes_the_note_away()
    {
        _rig.Note();

        _rig.Hub.Apply(isEnabled: false, _rig.Port);

        Assert.Null(Note);
    }

    [Fact]
    public async Task A_busy_ui_thread_gets_a_busy_answer_and_the_call_is_given_up()
    {
        using var rig = CompanionHubRig.Started(TimeSpan.FromMilliseconds(100));
        string body = McpWire.LegacyBody("tools/call", McpWire.Call("show_note", ("text", "trễ")));

        McpAnswer answer = await Task.Factory.StartNew(() => Send(rig, body), TaskCreationOptions.LongRunning);
        rig.RunUiQueue();

        Assert.True(answer.IsToolError);
        Assert.Contains("busy", answer.Text);
        Assert.Null(rig.Hub.Cues.Note);
    }

    [Fact]
    public async Task A_flood_of_calls_leaves_only_a_few_for_the_ui_thread()
    {
        const int Calls = 30;
        string body = McpWire.LegacyBody("tools/call", McpWire.Call("show_note", ("text", "nhiều")));

        List<Task<McpAnswer>> calls = Enumerable.Range(0, Calls)
            .Select(_ => Task.Factory.StartNew(() => Send(_rig, body), TaskCreationOptions.LongRunning))
            .ToList();
        var refused = new List<McpAnswer>();
        while (refused.Count < Calls - CompanionHub.MaxCuesWaiting)
        {
            Task<McpAnswer> done = await Task.WhenAny(calls);
            calls.Remove(done);
            refused.Add(await done);
        }

        Assert.All(refused, answer => Assert.Contains("busy", answer.Text));
        Assert.Equal(CompanionHub.MaxCuesWaiting, _rig.UiQueue.Count);
        while (calls.Any(call => !call.IsCompleted))
        {
            _rig.RunUiQueue();
            await Task.Yield();
        }
    }

    [Fact]
    public async Task A_call_waiting_when_the_pet_closes_shows_nothing()
    {
        string body = McpWire.LegacyBody("tools/call", McpWire.Call("show_note", ("text", "muộn")));
        Task<McpAnswer> call = Task.Factory.StartNew(() => Send(_rig, body), TaskCreationOptions.LongRunning);
        Assert.True(SpinWait.SpinUntil(() => !_rig.UiQueue.IsEmpty, TimeSpan.FromSeconds(30)));

        _rig.Hub.Dispose();
        _rig.RunUiQueue();
        McpAnswer answer = await call;

        // The listener is gone, so the connection is dropped instead of being answered.
        Assert.DoesNotContain("on screen", answer.Body);
        Assert.Null(Note);
    }

    [Fact]
    public void No_answer_holds_anything_about_the_user_or_the_machine_and_no_note_is_stored()
    {
        const string Project = "secret-project-991";
        const string Session = "secret-session-992";
        const string Text = "secret-note-993";
        _rig.Send(CompanionWire.Event(sessionId: Session, project: Project));
        string[] secrets =
        {
            Project, Session, Text, _rig.Token, _rig.DataRoot.Path, Path.GetFileName(_rig.DataRoot.Path),
            Environment.UserName, Environment.MachineName
        };
        var answers = new List<McpAnswer>
        {
            _rig.SendModern("server/discover"),
            _rig.SendModern("tools/list"),
            _rig.Mood(),
            _rig.Note(Text),
            _rig.Note(Text),
            _rig.SendModern("tools/call", McpWire.Call("show_note", ("text", Text), (Text, "x"))),
            _rig.SendModern("tools/call", McpWire.Call("set_mood", ("mood", Text))),
            _rig.SendModern(Text),
            _rig.Post(McpWire.LegacyBody("initialize"))
        };
        _rig.IsPetHidden = true;
        answers.Add(_rig.Note(Text));

        foreach (McpAnswer answer in answers)
        {
            foreach (string secret in secrets)
            {
                Assert.DoesNotContain(secret, answer.Head + answer.Body, StringComparison.OrdinalIgnoreCase);
            }
        }

        foreach (string file in Directory.EnumerateFiles(_rig.DataRoot.Path, "*", SearchOption.AllDirectories))
        {
            Assert.DoesNotContain(Text, File.ReadAllText(file));
        }
    }

    [Fact]
    public void A_tool_call_touches_no_session()
    {
        _rig.Send(CompanionWire.Event(eventName: "coding"));
        CompanionSession before = Assert.Single(_rig.Sessions);
        int entered = 0;
        _rig.Hub.Sessions.Entered += _ => entered++;

        _rig.Mood("celebrate");
        _rig.Note();

        Assert.Equal(0, entered);
        Assert.Equal(before, Assert.Single(_rig.Sessions));
    }

    // Without playing the UI thread, unlike the rig's own requests.
    private static McpAnswer Send(CompanionHubRig rig, string body)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(body);
        string head = CompanionWire.Head(
            rig.Port, rig.Token, bytes.Length, path: "/mcp", extra: $"MCP-Protocol-Version: {McpWire.Legacy}");
        return McpWire.Parse(CompanionWire.Exchange(rig.Port, head, bytes));
    }
}
