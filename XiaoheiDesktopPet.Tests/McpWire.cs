using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace XiaoheiDesktopPet.Tests;

internal sealed record McpAnswer(int Status, string Head, string Body)
{
    public JsonElement Json => JsonDocument.Parse(Body).RootElement;

    public JsonElement Result => Json.GetProperty("result");

    public int ErrorCode => Json.GetProperty("error").GetProperty("code").GetInt32();

    public string Text => Result.GetProperty("content")[0].GetProperty("text").GetString()!;

    public bool IsToolError => Result.GetProperty("isError").GetBoolean();
}

// Requests shaped as each revision's specification shows them.
internal static class McpWire
{
    public const string Modern = "2026-07-28";
    public const string Legacy = "2025-11-25";
    private const string Accept = "Accept: application/json, text/event-stream";

    public static McpAnswer Post(this CompanionHubRig rig, string body, params string[] headers)
        => rig.Exchange("POST", body, headers);

    public static McpAnswer Exchange(
        this CompanionHubRig rig, string method, string body, IReadOnlyList<string> headers)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(body);
        string head = CompanionWire.Head(
            rig.Port, rig.Token, bytes.Length, method, "/mcp", extra: headers.Append(Accept).ToArray());
        return Parse(rig.Pump(Task.Factory.StartNew(
            () => CompanionWire.Exchange(rig.Port, head, bytes), TaskCreationOptions.LongRunning)));
    }

    public static McpAnswer Parse(string reply)
    {
        int end = reply.IndexOf("\r\n\r\n", System.StringComparison.Ordinal);
        return end < 0
            ? new McpAnswer(CompanionWire.Status(reply), reply, string.Empty)
            : new McpAnswer(CompanionWire.Status(reply), reply[..end], reply[(end + 4)..]);
    }

    public static string ModernBody(
        string method, JsonObject? parameters = null, string version = Modern, string id = "1")
    {
        JsonObject all = parameters?.DeepClone().AsObject() ?? new JsonObject();
        all["_meta"] = new JsonObject
        {
            ["io.modelcontextprotocol/protocolVersion"] = version,
            ["io.modelcontextprotocol/clientInfo"] = new JsonObject { ["name"] = "test", ["version"] = "1" },
            ["io.modelcontextprotocol/clientCapabilities"] = new JsonObject()
        };
        return $"{{\"jsonrpc\":\"2.0\",\"id\":{id},\"method\":\"{method}\",\"params\":{all.ToJsonString()}}}";
    }

    public static string[] ModernHeaders(string method, string? tool = null, string version = Modern)
    {
        var headers = new List<string> { $"MCP-Protocol-Version: {version}", $"Mcp-Method: {method}" };
        if (tool != null)
        {
            headers.Add($"Mcp-Name: {tool}");
        }

        return headers.ToArray();
    }

    public static McpAnswer SendModern(this CompanionHubRig rig, string method, JsonObject? parameters = null)
        => rig.Post(
            ModernBody(method, parameters), ModernHeaders(method, parameters?["name"]?.GetValue<string>()));

    // Without an id it is a notification.
    public static string LegacyBody(string method, JsonObject? parameters = null, string? id = "1")
    {
        string head = id == null ? string.Empty : $"\"id\":{id},";
        string tail = parameters == null ? string.Empty : $",\"params\":{parameters.ToJsonString()}";
        return $"{{\"jsonrpc\":\"2.0\",{head}\"method\":\"{method}\"{tail}}}";
    }

    public static McpAnswer SendLegacy(
        this CompanionHubRig rig, string method, JsonObject? parameters = null, string? id = "1")
        => rig.Post(LegacyBody(method, parameters, id), $"MCP-Protocol-Version: {Legacy}");

    public static JsonObject Call(string tool, params (string Name, string Value)[] arguments)
        => new()
        {
            ["name"] = tool,
            ["arguments"] = new JsonObject(arguments.Select(
                argument => KeyValuePair.Create(argument.Name, (JsonNode?)JsonValue.Create(argument.Value))))
        };

    public static McpAnswer Mood(this CompanionHubRig rig, string mood = "happy")
        => rig.SendModern("tools/call", Call("set_mood", ("mood", mood)));

    public static McpAnswer Note(this CompanionHubRig rig, string text = "Xong rồi")
        => rig.SendModern("tools/call", Call("show_note", ("text", text)));
}
