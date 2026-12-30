using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Connectors;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

// The real exe, started the way the hooks page says Antigravity starts a command: through cmd.exe.
[Collection(CompanionSockets.Name)]
public sealed class AntigravityRelayTests
{
    private const int Attempts = 5;

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(2);

    private static readonly string Secrets = string.Join(
        ",",
        "\"conversationId\":\"c-1\"",
        "\"workspacePaths\":[\"C:\\\\Secret\\\\parent\\\\demo\",\"C:\\\\Secret\\\\other\"]",
        "\"cwd\":\"C:\\\\Secret\\\\cwd\"",
        "\"lastUserInput\":\"SECRET prompt\"",
        "\"transcriptPath\":\"C:\\\\Secret\\\\transcript.jsonl\"",
        "\"artifactDirectoryPath\":\"C:\\\\Secret\\\\artifacts\"",
        "\"modelName\":\"SECRET model\"",
        "\"toolCall\":{\"id\":\"SECRET\",\"name\":\"SECRET tool\",\"args\":{\"CommandLine\":\"SECRET command\"}}",
        "\"result\":\"SECRET output\"",
        "\"error\":\"SECRET failure\"",
        "\"reason\":\"SECRET reason\"",
        "\"terminationReason\":\"SECRET_REASON\"",
        "\"executionNum\":0",
        "\"fullyIdle\":true");

    // What Antigravity may do with the string in hooks.json: hand it to cmd as it stands, or inside quotes.
    private static readonly string[] Shells =
    {
        "/d /c {0}",
        "/d /s /c \"{0}\"",
        "/d /s /c \"chcp 850>nul&{0}\""
    };

    private static void Run(
        HookRelayProcess relay, Func<Process> start, string payload, Func<bool> arrived, string printed)
    {
        string last = string.Empty;
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            using Process process = start();
            try
            {
                HookRelayProcess.Feed(process, payload);
            }
            catch (IOException exception)
            {
                last = exception.Message;
                HookRelayProcess.Finish(process);
                continue;
            }

            (int exitCode, string output, TimeSpan lifetime) = HookRelayProcess.Finish(process);
            Assert.Equal(0, exitCode);
            Assert.Equal(printed, output);
            if ((lifetime < Limit) && arrived())
            {
                return;
            }

            last = $"The relay lived {lifetime.TotalMilliseconds:F0} ms.";
        }

        Assert.Fail(last);
    }

    private static CompanionBeacon PetOn(string dataRoot, int port)
    {
        Assert.NotNull(CompanionToken.LoadOrCreate(dataRoot));
        return new CompanionBeacon(dataRoot, port);
    }

    private static string Body(FakeCompanionListener listener)
    {
        string request = listener.Requests.Distinct().Single();
        return request[request.IndexOf("\r\n\r\n", StringComparison.Ordinal)..];
    }

    [Theory]
    [InlineData("PreInvocation", "PreInvocation")]
    [InlineData("PostToolUse", "PostToolUse")]
    [InlineData("Stop", "StopFailure")]
    public void Only_four_values_leave_the_relay_and_the_answer_holds_nothing(string hookEvent, string sent)
    {
        using var relay = new HookRelayProcess();
        using var listener = new FakeCompanionListener();
        using CompanionBeacon pet = PetOn(relay.PortableData, listener.Port);

        Run(
            relay,
            () => relay.Start("--hook", "--source", "antigravity", "--event", hookEvent),
            $"{{\"hookEventName\":\"{hookEvent}\",{Secrets}}}",
            () => listener.Requests.Count > 0,
            "{}");

        string body = Body(listener);
        Assert.DoesNotContain("secret", body, StringComparison.OrdinalIgnoreCase);
        JsonObject relayed = JsonNode.Parse(body)!.AsObject();
        Assert.Equal(new[] { "source", "sessionId", "event", "project" }, relayed.Select(member => member.Key));
        Assert.Equal("antigravity", (string?)relayed["source"]);
        Assert.Equal("c-1", (string?)relayed["sessionId"]);
        Assert.Equal(sent, (string?)relayed["event"]);
        Assert.Equal("demo", (string?)relayed["project"]);
    }

    [Fact]
    public void With_no_pet_the_answer_is_the_same()
    {
        using var relay = new HookRelayProcess();

        Run(
            relay,
            () => relay.Start("--hook", "--source", "antigravity", "--event", "Stop"),
            "{\"conversationId\":\"c-1\",\"terminationReason\":\"NO_TOOL_CALL\"}",
            () => true,
            "{}");
    }

    [Theory]
    [InlineData("PreToolUse", "{\"conversationId\":\"c-1\"}")]
    [InlineData("Stop", "not json")]
    [InlineData("Stop", "[]")]
    [InlineData("Stop", "")]
    public void Nothing_is_printed_for_another_event_or_a_broken_payload(string hookEvent, string payload)
    {
        using var relay = new HookRelayProcess();

        Run(
            relay,
            () => relay.Start("--hook", "--source", "antigravity", "--event", hookEvent),
            payload,
            () => true,
            string.Empty);
    }

    [Theory]
    [InlineData("plain")]
    [InlineData("app folder with spaces")]
    [InlineData("Thư mục của Mèo")]
    // No ";" here: the .NET host cannot start any program from a folder that holds one.
    [InlineData("bạn & tôi (x86) 'mới' ^ [1], a b=c")]
    public void The_command_written_to_the_config_reaches_the_pet_through_cmd(string folder)
    {
        using var relay = new HookRelayProcess(folder);
        using var rig = new AntigravityRig { Exe = Path.Combine(relay.AppDirectory, "XiaoheiDesktopPet.exe") };
        Assert.Equal(ConfigOutcome.Changed, rig.Connector().Connect().Outcome);
        string command = (string)rig.Document["xiaohei-desktop-pet"]!["Stop"]![0]!["command"]!;
        using var listener = new FakeCompanionListener();
        using CompanionBeacon pet = PetOn(relay.PortableData, listener.Port);

        for (int shell = 0; shell < Shells.Length; shell++)
        {
            string line = string.Format(Shells[shell], command);
            int before = listener.Requests.Count;
            Run(
                relay,
                () => relay.StartShell(line),
                $"{{\"conversationId\":\"shell-{shell}\",\"terminationReason\":\"NO_TOOL_CALL\"}}",
                () => listener.Requests.Count > before,
                "{}");
        }

        Assert.Equal(
            Shells.Length,
            listener.Requests.Distinct().Count(request => request.Contains("\"source\":\"antigravity\"")));
    }
}
