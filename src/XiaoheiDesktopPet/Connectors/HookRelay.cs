using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Platform;

namespace XiaoheiDesktopPet.Connectors;

public static class HookRelay
{
    public const string Switch = "--hook";
    public const int MaxPayloadBytes = 16 * 1024 * 1024;

    public const string SourceOption = "--source";
    private const int ReadBytes = 81920;
    private const int MaxEventLength = 64;
    // For the whole process, so that the runtime's own start counts: Claude Code gives all SessionEnd hooks
    // 1.5 s together. A slow start still leaves the send a moment.
    private const int ProcessMilliseconds = 1400;
    private const int ShortestWaitMilliseconds = 500;

    // What an event means is the pet's to say.
    private static readonly Dictionary<string, PayloadFields> Sources = new()
    {
        ["claude-code"] = new(
            "session_id", "hook_event_name", "cwd", "CLAUDE_PROJECT_DIR", "agent_id",
            new[] { "Stop", "StopFailure", "Interrupt", "SessionEnd" })
    };

    // A subagent's payload carries the main session's id, which only the main agent may finish or remove.
    private sealed record PayloadFields(
        string Session, string Event, string Folder, string ProjectVariable, string Subagent, string[] EndsSession);

    public static void Run(string[] args)
    {
        var relay = new Thread(() =>
        {
            try
            {
                Relay(args);
            }
            catch (Exception)
            {
                // A failing hook would reach the agent's user, and a crash would raise a Windows dialog.
            }
        })
        {
            IsBackground = true
        };
        relay.Start();

        using var process = Process.GetCurrentProcess();
        double spent = (DateTime.Now - process.StartTime).TotalMilliseconds;
        relay.Join((int)Math.Clamp(ProcessMilliseconds - spent, ShortestWaitMilliseconds, ProcessMilliseconds));
    }

    private static void Relay(string[] args)
    {
        // Taken before anything else is looked at: an agent reports a broken pipe when its hook leaves early.
        MemoryStream? payload = ReadToEnd(Console.OpenStandardInput());
        if ((payload == null) || (ValueOf(args, SourceOption) is not string source))
        {
            return;
        }

        // The stream overload skips a byte order mark.
        using JsonDocument document = JsonDocument.Parse(payload);
        JsonElement root = document.RootElement;
        RelayedHook? hook = null;
        if (source == AntigravityPayload.Source)
        {
            if (!AntigravityPayload.TryRead(root, ValueOf(args, AntigravityPayload.EventOption) ?? string.Empty, out hook))
            {
                return;
            }

            // Before the send, which may hang.
            AnswerNothing();
        }
        else if (Sources.TryGetValue(source, out PayloadFields? fields))
        {
            hook = Read(root, fields);
        }

        if (hook != null)
        {
            Send(Body(source, hook));
        }
    }

    private static string? ValueOf(string[] args, string option)
    {
        int value = Array.IndexOf(args, option) + 1;
        return (value > 0) && (value < args.Length) ? args[value] : null;
    }

    // An empty object, the documented way to say nothing: it approves, denies and adds nothing.
    private static void AnswerNothing()
    {
        using Stream output = Console.OpenStandardOutput();
        output.Write("{}"u8);
    }

    // Over the limit the rest is still read, for the same reason.
    private static MemoryStream? ReadToEnd(Stream input)
    {
        var payload = new MemoryStream();
        var chunk = new byte[ReadBytes];
        bool isTooLarge = false;
        int read;
        while ((read = input.Read(chunk)) > 0)
        {
            isTooLarge |= payload.Length + read > MaxPayloadBytes;
            if (!isTooLarge)
            {
                payload.Write(chunk, 0, read);
            }
        }

        payload.Position = 0;
        return isTooLarge ? null : payload;
    }

    private static RelayedHook? Read(JsonElement root, PayloadFields fields)
    {
        if (!CompanionEventReader.TryText(root, fields.Session, out string sessionId)
            || !CompanionEventReader.TryText(root, fields.Event, out string eventName)
            || (root.TryGetProperty(fields.Subagent, out _) && fields.EndsSession.Contains(eventName)))
        {
            return null;
        }

        CompanionEventReader.TryText(root, fields.Folder, out string folder);
        // The payload's folder follows the agent around, which would rename the session.
        string? project = Environment.GetEnvironmentVariable(fields.ProjectVariable);
        return new RelayedHook(sessionId, eventName, string.IsNullOrEmpty(project) ? folder : project);
    }

    private static byte[] Body(string source, RelayedHook hook)
    {
        var relayed = new JsonObject
        {
            ["source"] = source,
            ["sessionId"] = CompanionText.Clean(hook.SessionId, CompanionEventReader.MaxSessionIdLength),
            ["event"] = CompanionText.Clean(hook.Event, MaxEventLength),
            ["project"] = CompanionText.FolderName(hook.Folder, CompanionEventReader.MaxProjectLength)
        };
        return Encoding.UTF8.GetBytes(relayed.ToJsonString());
    }

    // Reads the data folder and never changes it; DataRoot.Resolve would write.
    private static void Send(byte[] body)
    {
        string[] dataRoots = DataRoot.Candidates(
            AppContext.BaseDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        foreach (string dataRoot in dataRoots)
        {
            // Nothing listens without the beacon, and whoever holds the port then must not get the token.
            if ((CompanionBeacon.ReadPort(dataRoot) is int port)
                && (CompanionToken.TryRead(dataRoot) is string token))
            {
                Post(port, token, body);
                return;
            }
        }
    }

    private static void Post(int port, string token, byte[] body)
    {
        using var handler = new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false };
        using var client = new HttpClient(handler);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{port}{CompanionServer.EventsPath}")
        {
            Content = new ByteArrayContent(body)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        client.Send(request).Dispose();
    }
}
