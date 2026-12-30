using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Connectors;
using XiaoheiDesktopPet.Platform;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

[Collection(CompanionSockets.Name)]
public sealed class HookRelayTests : IDisposable
{
    private const int Attempts = 5;

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(2);
    private static readonly string[] ClaudeCode = { "--hook", "--source", "claude-code" };

    private readonly HookRelayProcess _relay = new();

    public void Dispose() => _relay.Dispose();

    private static string Payload(
        string eventName = "PreToolUse", string cwd = @"C:\Work\demo", string extra = "", string sessionId = "s1")
        => $"{{\"session_id\":\"{sessionId}\",\"hook_event_name\":\"{eventName}\",\"cwd\":{JsonValue.Create(cwd).ToJsonString()}"
            + $"{extra}}}";

    // What a pet with the server on leaves for a relay: a token in its data folder and the port in memory.
    private static CompanionBeacon PetOn(string dataRoot, int port)
    {
        Assert.NotNull(CompanionToken.LoadOrCreate(dataRoot));
        return new CompanionBeacon(dataRoot, port);
    }

    private void Run(string payload, params string[] arguments)
        => RunUntil(() => true, payload, () => _relay.Start(arguments.Length == 0 ? ClaudeCode : arguments));

    // The tests may themselves run under Claude Code, which sets the folder of its project.
    private void Deliver(FakeCompanionListener listener, string payload, string projectFolder = "")
        => RunUntil(
            () => listener.Requests.Count > 0,
            payload,
            () => _relay.Start(new[] { ("CLAUDE_PROJECT_DIR", projectFolder) }, ClaudeCode));

    // A busy machine can starve any new process, so a run that is late or gets nothing out in time is tried
    // again. A relay that breaks its limit does so every time. Exit code and output get no second chance.
    private static void RunUntil(Func<bool> arrived, string payload, Func<Process> start, bool close = true)
    {
        string last = string.Empty;
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            using Process process = start();
            try
            {
                HookRelayProcess.Feed(process, payload, close);
            }
            catch (IOException exception)
            {
                last = exception.Message;
                LeftQuietly(process);
                continue;
            }

            TimeSpan lifetime = LeftQuietly(process);
            if ((lifetime < Limit) && arrived())
            {
                return;
            }

            last = $"The relay lived {lifetime.TotalMilliseconds:F0} ms.";
        }

        Assert.Fail(last);
    }

    private static TimeSpan LeftQuietly(Process process)
    {
        (int exitCode, string printed, TimeSpan lifetime) = HookRelayProcess.Finish(process);
        Assert.Equal(0, exitCode);
        Assert.Equal(string.Empty, printed);
        return lifetime;
    }

    private static JsonObject Body(FakeCompanionListener listener)
    {
        string request = Assert.Single(listener.Requests.Distinct());
        return JsonNode.Parse(request[request.IndexOf("\r\n\r\n", StringComparison.Ordinal)..])!.AsObject();
    }

    // Silence alone could be a relay that failed: the same pet has to get the next ordinary event, and only it.
    private void AssertNothingArrivedBefore(FakeCompanionListener listener)
    {
        Deliver(listener, Payload(sessionId: "next"));

        Assert.Equal("next", (string?)Body(listener)["sessionId"]);
    }

    [Fact]
    public void The_command_written_to_the_config_reaches_the_pet_from_a_folder_with_such_a_name()
    {
        using var relay = new HookRelayProcess("Thư mục của Mèo & bạn 100% 'mới' (1)");
        using var rig = new ClaudeCodeRig { Exe = Path.Combine(relay.AppDirectory, "XiaoheiDesktopPet.exe") };
        Assert.Equal(ConfigOutcome.Changed, rig.Connector().Connect().Outcome);
        JsonNode hook = rig.Document["hooks"]!["PreToolUse"]![0]!["hooks"]![0]!;
        string[] arguments = hook["args"]!.AsArray().Select(argument => (string)argument!).ToArray();
        using var listener = new FakeCompanionListener();
        using CompanionBeacon pet = PetOn(relay.PortableData, listener.Port);

        // As Claude Code starts a hook that has "args": the program itself, with no shell in between.
        RunUntil(
            () => listener.Requests.Count > 0,
            Payload(),
            () => relay.StartProgram((string)hook["command"]!, arguments));

        Assert.Equal("claude-code", (string?)Body(listener)["source"]);
    }

    [Fact]
    public void Only_the_source_session_event_and_folder_name_leave_the_relay()
    {
        using var listener = new FakeCompanionListener();
        using CompanionBeacon pet = PetOn(_relay.PortableData, listener.Port);

        Deliver(listener, Payload(cwd: @"C:\secret-path\demo", extra:
            ",\"transcript_path\":\"C:/secret-transcript.jsonl\",\"prompt\":\"secret-prompt\""
            + ",\"tool_name\":\"secret-tool\",\"tool_input\":{\"command\":\"secret-command\","
            + "\"file_path\":\"C:/secret-file\",\"content\":\"secret-content\"}"
            + ",\"tool_response\":{\"stdout\":\"secret-output\"},\"last_assistant_message\":\"secret-answer\""));

        string request = Assert.Single(listener.Requests.Distinct());
        Assert.StartsWith("POST /events HTTP/1.1\r\n", request);
        Assert.DoesNotContain("secret", request);
        Assert.Equal(
            "{\"source\":\"claude-code\",\"sessionId\":\"s1\",\"event\":\"PreToolUse\",\"project\":\"demo\"}",
            Body(listener).ToJsonString());
    }

    [Theory]
    [InlineData(@"C:\", "C")]
    [InlineData(@"\\server\share\demo\", "demo")]
    [InlineData(@"\\wsl$\Ubuntu\home\someone\demo", "demo")]
    [InlineData("/home/someone/dự án/", "dự án")]
    public void Only_the_last_folder_of_the_working_directory_is_sent(string cwd, string project)
    {
        using var listener = new FakeCompanionListener();
        using CompanionBeacon pet = PetOn(_relay.PortableData, listener.Port);

        Deliver(listener, Payload(cwd: cwd));

        Assert.Equal(project, (string?)Body(listener)["project"]);
    }

    [Fact]
    public void The_name_of_a_session_stays_when_its_agent_changes_folder()
    {
        using var listener = new FakeCompanionListener();
        using CompanionBeacon pet = PetOn(_relay.PortableData, listener.Port);

        Deliver(listener, Payload(cwd: @"C:\Work\demo\src"), projectFolder: @"C:\Work\demo");

        Assert.Equal("demo", (string?)Body(listener)["project"]);
    }

    [Theory]
    [InlineData("Stop")]
    [InlineData("StopFailure")]
    [InlineData("Interrupt")]
    [InlineData("SessionEnd")]
    public void A_subagent_cannot_finish_or_remove_the_session(string eventName)
    {
        using var listener = new FakeCompanionListener();
        using CompanionBeacon pet = PetOn(_relay.PortableData, listener.Port);

        Run(Payload(eventName, extra: ",\"agent_id\":\"a1\""));

        AssertNothingArrivedBefore(listener);
    }

    [Fact]
    public void A_subagent_at_work_is_reported_for_the_session()
    {
        using var listener = new FakeCompanionListener();
        using CompanionBeacon pet = PetOn(_relay.PortableData, listener.Port);

        Deliver(listener, Payload(extra: ",\"agent_id\":\"a1\""));

        Assert.Equal("s1", (string?)Body(listener)["sessionId"]);
    }

    [Fact]
    public void The_running_pet_shows_what_the_agent_does()
    {
        var events = new System.Collections.Concurrent.ConcurrentQueue<Action>();
        using var hub = new CompanionHub(_relay.PortableData, events.Enqueue, () => 0);
        for (int attempt = 0; (attempt < 5) && (hub.Status != CompanionServerStatus.Running); attempt++)
        {
            hub.Apply(isEnabled: true, CompanionWire.FreePort());
        }

        RunUntil(
            () => SpinWait.SpinUntil(() => !events.IsEmpty, Limit),
            Payload("UserPromptSubmit"),
            () => _relay.Start(ClaudeCode));
        while (events.TryDequeue(out Action? action))
        {
            action();
        }

        Assert.Equal(
            new CompanionSession("claude-code", "s1", CompanionState.Thinking, "demo", 0),
            Assert.Single(hub.Sessions.All));
    }

    [Fact]
    public void A_pet_that_keeps_its_data_in_the_user_profile_is_found()
    {
        using var listener = new FakeCompanionListener();
        using CompanionBeacon pet = PetOn(_relay.ProfileData, listener.Port);

        Deliver(listener, Payload());

        Assert.False(Directory.Exists(_relay.PortableData));
    }

    [Fact]
    public void Nothing_is_sent_when_no_pet_runs_on_the_data_folder()
    {
        using var listener = new FakeCompanionListener();
        Assert.NotNull(CompanionToken.LoadOrCreate(_relay.PortableData));
        using var otherPet = new CompanionBeacon(Path.Combine(_relay.Root, "another pet"), listener.Port);

        Run(Payload());
        using CompanionBeacon pet = PetOn(_relay.PortableData, listener.Port);

        AssertNothingArrivedBefore(listener);
    }

    [Fact]
    public void A_server_that_never_answers_does_not_keep_the_relay()
    {
        using var listener = new FakeCompanionListener(reply: null);
        using CompanionBeacon pet = PetOn(_relay.PortableData, listener.Port);

        Deliver(listener, Payload());
    }

    [Fact]
    public void A_port_nobody_listens_on_does_not_keep_the_relay()
    {
        using CompanionBeacon pet = PetOn(_relay.PortableData, CompanionWire.FreePort());

        Run(Payload());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Without_a_readable_token_nothing_is_sent(bool isLocked)
    {
        using var listener = new FakeCompanionListener();
        using var pet = new CompanionBeacon(_relay.PortableData, listener.Port);
        using FileStream? held = isLocked ? LockedToken() : null;

        Run(Payload());

        Assert.Empty(listener.Requests);
    }

    private FileStream LockedToken()
    {
        Assert.NotNull(CompanionToken.LoadOrCreate(_relay.PortableData));
        return new FileStream(
            Path.Combine(_relay.PortableData, CompanionToken.FileName), FileMode.Open, FileAccess.Read, FileShare.None);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{\"session_id\":\"s1\",")]
    [InlineData("[1,2]")]
    [InlineData("{\"hook_event_name\":\"Stop\"}")]
    [InlineData("{\"session_id\":7,\"hook_event_name\":\"Stop\"}")]
    [InlineData("{\"session_id\":\"\\ud800\",\"hook_event_name\":\"Stop\"}")]
    public void Input_that_is_no_hook_payload_is_dropped(string payload)
    {
        using var listener = new FakeCompanionListener();
        using CompanionBeacon pet = PetOn(_relay.PortableData, listener.Port);

        Run(payload);

        AssertNothingArrivedBefore(listener);
    }

    [Theory]
    [InlineData("--hook")]
    [InlineData("--hook", "--source")]
    [InlineData("--hook", "--source", "someone-else")]
    [InlineData("--hook", "--source", "manual")]
    public void An_unknown_or_missing_source_is_dropped(params string[] arguments)
    {
        using var listener = new FakeCompanionListener();
        using CompanionBeacon pet = PetOn(_relay.PortableData, listener.Port);

        // Larger than the pipe holds, so leaving early would show.
        Run(Payload(extra: $",\"prompt\":\"{new string('x', 1024 * 1024)}\""), arguments);

        AssertNothingArrivedBefore(listener);
    }

    [Fact]
    public void Input_that_never_closes_does_not_keep_the_relay()
    {
        RunUntil(() => true, "{", () => _relay.Start(ClaudeCode), close: false);
    }

    [Fact]
    public void A_large_payload_is_reported_though_its_fields_come_last()
    {
        using var listener = new FakeCompanionListener();
        using CompanionBeacon pet = PetOn(_relay.PortableData, listener.Port);
        string content = new('x', 5 * 1024 * 1024);

        Deliver(listener, $"{{\"tool_input\":{{\"content\":\"{content}\"}},\"cwd\":\"demo\","
            + "\"session_id\":\"s1\",\"hook_event_name\":\"PreToolUse\"}");

        Assert.Equal("s1", (string?)Body(listener)["sessionId"]);
    }

    [Fact]
    public void A_payload_above_the_limit_is_taken_in_full_and_dropped()
    {
        using var listener = new FakeCompanionListener();
        using CompanionBeacon pet = PetOn(_relay.PortableData, listener.Port);

        Run(Payload(extra: $",\"tool_response\":\"{new string('x', HookRelay.MaxPayloadBytes)}\""));

        AssertNothingArrivedBefore(listener);
    }

    [Fact]
    public void Neither_a_redirect_nor_a_proxy_takes_the_token_elsewhere()
    {
        using var elsewhere = new FakeCompanionListener();
        using var listener = new FakeCompanionListener(
            $"HTTP/1.1 307 Temporary Redirect\r\nLocation: http://127.0.0.1:{elsewhere.Port}/events\r\n"
            + "Content-Length: 0\r\nConnection: close\r\n\r\n");
        using CompanionBeacon pet = PetOn(_relay.PortableData, listener.Port);
        string proxy = $"http://127.0.0.1:{elsewhere.Port}";

        RunUntil(
            () => listener.Requests.Count > 0,
            Payload(),
            () => _relay.Start(new[] { ("HTTP_PROXY", proxy), ("ALL_PROXY", proxy) }, ClaudeCode));

        Assert.Empty(elsewhere.Requests);
    }

    [Fact]
    public void Running_it_writes_nothing_and_leaves_the_pet_alone()
    {
        using var listener = new FakeCompanionListener();
        using var profilePet = PetOn(_relay.ProfileData, listener.Port);
        using SingleInstanceLock? running = SingleInstanceLock.TryAcquire(_relay.ProfileData);
        using SingleInstanceLock? portable = SingleInstanceLock.TryAcquire(_relay.PortableData);
        using var broughtForward = new ManualResetEventSlim();
        running!.OnSecondLaunch(broughtForward.Set);
        portable!.OnSecondLaunch(broughtForward.Set);
        string[] before = Contents();

        Deliver(listener, Payload());

        Assert.Equal(before, Contents());
        Assert.False(broughtForward.Wait(TimeSpan.FromMilliseconds(200)));
    }

    private string[] Contents()
        => Directory.GetFileSystemEntries(_relay.Root, "*", SearchOption.AllDirectories)
            .Select(path => $"{path} {File.GetLastWriteTimeUtc(path):O}")
            .Order(StringComparer.Ordinal)
            .ToArray();

    [Fact]
    public void The_relay_loads_none_of_the_pet_interface()
    {
        using var listener = new FakeCompanionListener(reply: null);
        using CompanionBeacon pet = PetOn(_relay.PortableData, listener.Port);
        string[] loaded = ModulesOfAWaitingRelay(listener);

        Assert.Contains("System.Net.Http.dll", loaded);
        foreach (string module in new[]
        {
            "PresentationCore.dll", "PresentationFramework.dll", "System.Windows.Forms.dll", "wpfgfx_cor3.dll"
        })
        {
            Assert.DoesNotContain(module, loaded);
        }
    }

    // Taken while the relay waits for a reply, after all its work. On a busy machine it can leave first.
    private string[] ModulesOfAWaitingRelay(FakeCompanionListener listener)
    {
        var misses = new List<string>();
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            using Process process = _relay.Start(ClaudeCode);
            HookRelayProcess.Feed(process, Payload());
            bool isWaiting = listener.Requests.TryTake(out _, Limit);
            try
            {
                string[] loaded = process.Modules.Cast<ProcessModule>().Select(module => module.ModuleName).ToArray();
                TimeSpan lifetime = LeftQuietly(process);
                if (isWaiting)
                {
                    return loaded;
                }

                misses.Add($"sent nothing in {lifetime.TotalMilliseconds:F0} ms");
            }
            catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
            {
                misses.Add(exception.Message);
            }
        }

        throw new InvalidOperationException($"No relay could be looked at while it waited: {string.Join("; ", misses)}");
    }
}
