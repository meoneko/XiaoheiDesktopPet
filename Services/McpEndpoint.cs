using System.Collections.Specialized;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

// The Model Context Protocol over Streamable HTTP, answered in plain JSON. Two revisions, told apart request by
// request, so nothing is remembered between requests.
internal sealed class McpEndpoint
{
    private const string Modern = "2026-07-28";
    private const string Legacy = "2025-11-25";

    private const string JsonRpc = "2.0";
    private const string Initialize = "initialize";
    private const string Ping = "ping";
    private const string Discover = "server/discover";
    private const string ListTools = "tools/list";
    private const string CallTool = "tools/call";

    private const string MetaVersion = "io.modelcontextprotocol/protocolVersion";
    private const string MetaCapabilities = "io.modelcontextprotocol/clientCapabilities";
    private const string MetaServer = "io.modelcontextprotocol/serverInfo";
    private const string Base64Start = "=?base64?";
    private const string Base64End = "?=";

    private const int ParseError = -32700;
    private const int InvalidRequest = -32600;
    private const int MethodNotFound = -32601;
    private const int InvalidParams = -32602;
    private const int HeaderMismatch = -32020;
    private const int UnsupportedVersion = -32022;

    private const int CacheMilliseconds = 300_000;
    private const int MaxVersionLength = 32;

    private readonly Func<CompanionCue, Task<CompanionCueOutcome>> _show;

    public McpEndpoint(Func<CompanionCue, Task<CompanionCueOutcome>> show) => _show = show;

    public async Task<CompanionReply> AnswerAsync(NameValueCollection headers, ReadOnlyMemory<byte> body)
    {
        Answer answer;
        try
        {
            answer = Read(headers, body);
        }
        // InvalidOperationException is text that is not UTF-8 or holds half of a surrogate pair.
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return Error(HttpStatusCode.BadRequest, null, ParseError, "Parse error").Reply;
        }

        if (answer.Cue == null)
        {
            return answer.Reply;
        }

        CompanionCueOutcome outcome = await _show(answer.Cue).ConfigureAwait(false);
        return Success(answer.Id, McpTools.Result(answer.Cue, outcome), answer.IsModern).Reply;
    }

    private static Answer Read(NameValueCollection headers, ReadOnlyMemory<byte> body)
    {
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement root = document.RootElement;
        // A batch is an array, which neither revision allows.
        if ((root.ValueKind != JsonValueKind.Object)
            || !CompanionEventReader.TryText(root, "jsonrpc", out string rpc) || (rpc != JsonRpc)
            || !CompanionEventReader.TryText(root, "method", out string method))
        {
            return NotARequest();
        }

        bool isNotification = !root.TryGetProperty("id", out JsonElement sentId);
        if (!isNotification && (sentId.ValueKind is not (JsonValueKind.String or JsonValueKind.Number)))
        {
            return NotARequest();
        }

        if (!isNotification && (sentId.ValueKind == JsonValueKind.String))
        {
            // Throws for half a surrogate pair now, before the reply would fail to write it after showing a cue.
            _ = sentId.GetString();
        }

        JsonElement? parameters = null;
        if (root.TryGetProperty("params", out JsonElement sent))
        {
            if (sent.ValueKind != JsonValueKind.Object)
            {
                return NotARequest();
            }

            parameters = sent;
        }

        JsonNode? id = isNotification ? null : JsonNode.Parse(sentId.GetRawText());
        JsonElement? meta = Object(parameters, "_meta");
        string? header = headers["MCP-Protocol-Version"];
        string? stated = (meta is JsonElement fields) && CompanionEventReader.TryText(fields, MetaVersion, out string text)
            ? text
            : null;

        if (isNotification)
        {
            string? declared = stated ?? header;
            return declared is Modern or Legacy
                ? new Answer(new CompanionReply((int)HttpStatusCode.Accepted))
                : RefuseVersion(null, declared);
        }

        bool isModern = (stated != null) || (header == Modern);
        if (isModern)
        {
            return CheckModern(headers, id, method, parameters, meta, stated) ?? Modernly(id, method, parameters);
        }

        // initialize comes before a version is agreed, so it needs no header.
        if ((method != Initialize) && (header != Legacy))
        {
            return RefuseVersion(id, header);
        }

        return Formerly(id, method, parameters);
    }

    private static Answer? CheckModern(
        NameValueCollection headers,
        JsonNode? id,
        string method,
        JsonElement? parameters,
        JsonElement? meta,
        string? stated)
    {
        string? header = headers["MCP-Protocol-Version"];
        if (header == null)
        {
            return Mismatch(id, "MCP-Protocol-Version is required");
        }

        if (stated == null)
        {
            return Missing(id, MetaVersion);
        }

        if (header != stated)
        {
            return Mismatch(id, "MCP-Protocol-Version differs from the body");
        }

        if (stated != Modern)
        {
            return RefuseVersion(id, stated);
        }

        if (headers["Mcp-Method"] != method)
        {
            return Mismatch(id, "Mcp-Method is missing or differs from the body");
        }

        if ((method == CallTool) && (parameters is JsonElement call)
            && CompanionEventReader.TryText(call, "name", out string name) && (Decoded(headers["Mcp-Name"]) != name))
        {
            return Mismatch(id, "Mcp-Name is missing or differs from the body");
        }

        return Object(meta, MetaCapabilities) == null ? Missing(id, MetaCapabilities) : null;
    }

    private static Answer Modernly(JsonNode? id, string method, JsonElement? parameters)
    {
        return method switch
        {
            Discover => Success(id, Cacheable(Discovery()), isModern: true),
            ListTools => Success(id, Cacheable(new JsonObject { ["tools"] = McpTools.List() }), isModern: true),
            CallTool => Call(id, parameters, isModern: true),
            _ => Error(HttpStatusCode.NotFound, id, MethodNotFound, "Method not found")
        };
    }

    private static Answer Formerly(JsonNode? id, string method, JsonElement? parameters)
    {
        return method switch
        {
            Initialize => Success(id, Welcome(), isModern: false),
            Ping => Success(id, new JsonObject(), isModern: false),
            ListTools => Success(id, new JsonObject { ["tools"] = McpTools.List() }, isModern: false),
            CallTool => Call(id, parameters, isModern: false),
            _ => Error(HttpStatusCode.OK, id, MethodNotFound, "Method not found")
        };
    }

    private static Answer Call(JsonNode? id, JsonElement? parameters, bool isModern)
    {
        if ((parameters is not JsonElement call) || !CompanionEventReader.TryText(call, "name", out string tool))
        {
            return Error(HttpStatusCode.OK, id, InvalidParams, "Invalid params");
        }

        // The name sent is not repeated back.
        if (!McpTools.IsKnown(tool))
        {
            return Error(HttpStatusCode.OK, id, InvalidParams, "Unknown tool");
        }

        if (!call.TryGetProperty("arguments", out JsonElement arguments))
        {
            arguments = default;
        }
        else if (arguments.ValueKind != JsonValueKind.Object)
        {
            return Error(HttpStatusCode.OK, id, InvalidParams, "Invalid params");
        }

        JsonElement? given = arguments.ValueKind == JsonValueKind.Object ? arguments : null;
        return McpTools.Read(tool, given, out string refusal) is CompanionCue cue
            ? new Answer(default, cue, id, isModern)
            : Success(id, McpTools.Result(refusal, isError: true), isModern);
    }

    private static JsonObject Discovery()
    {
        return new JsonObject
        {
            ["supportedVersions"] = Versions(),
            ["capabilities"] = Capabilities()
        };
    }

    private static JsonObject Welcome()
    {
        return new JsonObject
        {
            ["protocolVersion"] = Legacy,
            ["capabilities"] = Capabilities(),
            ["serverInfo"] = ServerInfo()
        };
    }

    private static JsonArray Versions() => new(Modern, Legacy);

    private static JsonObject Capabilities() => new() { ["tools"] = new JsonObject() };

    // Fixed, so it says nothing about this install.
    private static JsonObject ServerInfo() => new() { ["name"] = "xiaohei-desktop-pet", ["version"] = "1.0.0" };

    private static JsonObject Cacheable(JsonObject result)
    {
        result["ttlMs"] = CacheMilliseconds;
        result["cacheScope"] = "private";
        return result;
    }

    private static Answer Success(JsonNode? id, JsonObject result, bool isModern)
    {
        if (isModern)
        {
            result["resultType"] = "complete";
            result["_meta"] = new JsonObject { [MetaServer] = ServerInfo() };
        }

        var reply = new JsonObject { ["jsonrpc"] = JsonRpc, ["id"] = id?.DeepClone(), ["result"] = result };
        return new Answer(Json(HttpStatusCode.OK, reply));
    }

    private static Answer Error(HttpStatusCode status, JsonNode? id, int code, string message, JsonObject? data = null)
    {
        var error = new JsonObject { ["code"] = code, ["message"] = message };
        if (data != null)
        {
            error["data"] = data;
        }

        var reply = new JsonObject { ["jsonrpc"] = JsonRpc, ["error"] = error };
        if (id != null)
        {
            reply["id"] = id.DeepClone();
        }

        return new Answer(Json(status, reply));
    }

    private static CompanionReply Json(HttpStatusCode status, JsonObject reply)
        => new((int)status, Encoding.UTF8.GetBytes(reply.ToJsonString()));

    private static Answer NotARequest()
        => Error(HttpStatusCode.BadRequest, null, InvalidRequest, "Invalid request");

    private static Answer Mismatch(JsonNode? id, string reason)
        => Error(HttpStatusCode.BadRequest, id, HeaderMismatch, $"Header mismatch: {reason}");

    private static Answer Missing(JsonNode? id, string field)
        => Error(HttpStatusCode.BadRequest, id, InvalidParams, $"Invalid params: _meta {field} is required");

    // No version at all is a missing header; any other is one this server does not speak that way.
    private static Answer RefuseVersion(JsonNode? id, string? version)
    {
        if (version == null)
        {
            return Mismatch(id, "MCP-Protocol-Version is required");
        }

        var data = new JsonObject
        {
            ["supported"] = Versions(),
            ["requested"] = CompanionText.Clean(version, MaxVersionLength)
        };
        return Error(HttpStatusCode.BadRequest, id, UnsupportedVersion, "Unsupported protocol version", data);
    }

    private static JsonElement? Object(JsonElement? parent, string name)
    {
        return (parent is JsonElement element) && element.TryGetProperty(name, out JsonElement child)
            && (child.ValueKind == JsonValueKind.Object)
                ? child
                : null;
    }

    // A name that is not plain ASCII comes Base64 encoded between two marks.
    private static string? Decoded(string? header)
    {
        if ((header == null) || (header.Length < Base64Start.Length + Base64End.Length)
            || !header.StartsWith(Base64Start, StringComparison.Ordinal)
            || !header.EndsWith(Base64End, StringComparison.Ordinal))
        {
            return header;
        }

        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(header[Base64Start.Length..^Base64End.Length]));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    // Either a finished reply, or the cue a tool call has yet to show.
    private readonly record struct Answer(
        CompanionReply Reply, CompanionCue? Cue = null, JsonNode? Id = null, bool IsModern = false);
}
