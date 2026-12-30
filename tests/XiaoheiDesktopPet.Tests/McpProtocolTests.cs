using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Companion;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

[Collection(CompanionSockets.Name)]
public sealed class McpProtocolTests : IDisposable
{
    private readonly CompanionHubRig _rig = CompanionHubRig.Started();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public void A_current_client_discovers_the_server()
    {
        McpAnswer answer = _rig.SendModern("server/discover");

        Assert.Equal(200, answer.Status);
        Assert.Contains("Content-Type: application/json", answer.Head);
        JsonElement result = answer.Result;
        Assert.Equal("complete", result.GetProperty("resultType").GetString());
        Assert.Equal(
            new[] { McpWire.Modern, McpWire.Legacy },
            result.GetProperty("supportedVersions").EnumerateArray().Select(version => version.GetString()));
        Assert.True(result.GetProperty("capabilities").TryGetProperty("tools", out _));
        Assert.True(result.GetProperty("ttlMs").GetInt32() >= 0);
        Assert.Equal("private", result.GetProperty("cacheScope").GetString());
        JsonElement server = result.GetProperty("_meta").GetProperty("io.modelcontextprotocol/serverInfo");
        Assert.Equal("xiaohei-desktop-pet", server.GetProperty("name").GetString());
        Assert.NotEmpty(server.GetProperty("version").GetString()!);
    }

    [Fact]
    public void A_current_client_lists_the_two_tools_and_calls_them()
    {
        McpAnswer list = _rig.SendModern("tools/list");
        McpAnswer mood = _rig.Mood();
        McpAnswer note = _rig.Note();

        Assert.Equal(200, list.Status);
        Assert.Equal("complete", list.Result.GetProperty("resultType").GetString());
        Assert.True(list.Result.GetProperty("ttlMs").GetInt32() >= 0);
        Assert.Equal("private", list.Result.GetProperty("cacheScope").GetString());
        AssertTools(list.Result);
        foreach (McpAnswer call in new[] { mood, note })
        {
            Assert.Equal(200, call.Status);
            Assert.Equal("complete", call.Result.GetProperty("resultType").GetString());
            Assert.False(call.IsToolError);
        }

        Assert.Equal("Xong rồi", _rig.Hub.Cues.Note?.Text);
    }

    [Theory]
    [InlineData(McpWire.Legacy)]
    [InlineData("2025-06-18")]
    [InlineData("1999-01-01")]
    [InlineData("2099-01-01")]
    public void An_older_client_is_offered_the_last_revision_with_initialize(string requested)
    {
        var parameters = new JsonObject
        {
            ["protocolVersion"] = requested,
            ["capabilities"] = new JsonObject(),
            ["clientInfo"] = new JsonObject { ["name"] = "test", ["version"] = "1" }
        };

        McpAnswer answer = _rig.Post(McpWire.LegacyBody("initialize", parameters));

        Assert.Equal(200, answer.Status);
        Assert.Equal(McpWire.Legacy, answer.Result.GetProperty("protocolVersion").GetString());
        Assert.True(answer.Result.GetProperty("capabilities").TryGetProperty("tools", out _));
        Assert.Equal("xiaohei-desktop-pet", answer.Result.GetProperty("serverInfo").GetProperty("name").GetString());
        Assert.DoesNotContain("Mcp-Session-Id", answer.Head, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void An_older_client_lists_and_calls_after_initialize()
    {
        McpAnswer ready = _rig.SendLegacy("notifications/initialized", id: null);
        McpAnswer ping = _rig.SendLegacy("ping");
        McpAnswer list = _rig.SendLegacy("tools/list");
        McpAnswer call = _rig.SendLegacy("tools/call", McpWire.Call("show_note", ("text", "chào")));

        Assert.Equal(202, ready.Status);
        Assert.Empty(ready.Body);
        Assert.Equal("{}", ping.Result.GetRawText());
        AssertTools(list.Result);
        Assert.False(list.Result.TryGetProperty("resultType", out _));
        Assert.False(call.IsToolError);
        Assert.Equal("chào", _rig.Hub.Cues.Note?.Text);
    }

    [Fact]
    public void A_current_notification_is_accepted_without_a_body()
    {
        McpAnswer answer = _rig.Post(
            "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/cancelled\"}",
            McpWire.ModernHeaders("notifications/cancelled"));

        Assert.Equal(202, answer.Status);
        Assert.Empty(answer.Body);
    }

    [Theory]
    [InlineData("1900-01-01")]
    [InlineData("2027-01-01")]
    public void A_current_request_of_an_unsupported_version_is_told_the_supported_ones(string version)
    {
        McpAnswer answer = _rig.Post(
            McpWire.ModernBody("tools/list", version: version), McpWire.ModernHeaders("tools/list", version: version));

        Assert.Equal(400, answer.Status);
        Assert.Equal(-32022, answer.ErrorCode);
        JsonElement data = answer.Json.GetProperty("error").GetProperty("data");
        Assert.Equal(version, data.GetProperty("requested").GetString());
        Assert.Equal(
            new[] { McpWire.Modern, McpWire.Legacy },
            data.GetProperty("supported").EnumerateArray().Select(entry => entry.GetString()));
    }

    [Theory]
    [InlineData("2025-06-18")]
    [InlineData("2025-03-26")]
    [InlineData("2024-11-05")]
    [InlineData("latest")]
    public void An_older_request_of_another_revision_is_refused(string version)
    {
        McpAnswer answer = _rig.Post(McpWire.LegacyBody("tools/list"), $"MCP-Protocol-Version: {version}");

        Assert.Equal(400, answer.Status);
        Assert.Equal(-32022, answer.ErrorCode);
    }

    [Fact]
    public void A_request_without_a_version_header_is_refused_unless_it_is_initialize()
    {
        foreach (string body in new[] { McpWire.LegacyBody("tools/list"), McpWire.ModernBody("tools/list") })
        {
            McpAnswer answer = _rig.Post(body);

            Assert.Equal(400, answer.Status);
            Assert.Equal(-32020, answer.ErrorCode);
        }
    }

    public static TheoryData<string, string[]> WrongHeaders => new()
    {
        { "no Mcp-Method", new[] { "MCP-Protocol-Version: 2026-07-28", "Mcp-Name: set_mood" } },
        { "other Mcp-Method", McpWire.ModernHeaders("tools/list", "set_mood") },
        { "Mcp-Method in other case", McpWire.ModernHeaders("Tools/Call", "set_mood") },
        { "no Mcp-Name", McpWire.ModernHeaders("tools/call") },
        { "other Mcp-Name", McpWire.ModernHeaders("tools/call", "show_note") },
        { "broken Base64", McpWire.ModernHeaders("tools/call", "=?base64?***?=") },
        { "other version", McpWire.ModernHeaders("tools/call", "set_mood", McpWire.Legacy) }
    };

    [Theory]
    [MemberData(nameof(WrongHeaders))]
    public void Headers_that_do_not_match_the_body_are_refused(string name, string[] headers)
    {
        McpAnswer answer = _rig.Post(
            McpWire.ModernBody("tools/call", McpWire.Call("set_mood", ("mood", "happy"))), headers);

        Assert.True(answer.Status == 400, name);
        Assert.Equal(-32020, answer.ErrorCode);
    }

    [Fact]
    public void A_tool_name_may_come_encoded()
    {
        McpAnswer answer = _rig.Post(
            McpWire.ModernBody("tools/call", McpWire.Call("set_mood", ("mood", "happy"))),
            McpWire.ModernHeaders("tools/call", "=?base64?c2V0X21vb2Q=?="));

        Assert.Equal(200, answer.Status);
        Assert.False(answer.IsToolError);
    }

    [Theory]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\"}")]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\",\"params\":{\"_meta\":"
        + "{\"io.modelcontextprotocol/protocolVersion\":\"2026-07-28\"}}}")]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\",\"params\":{\"_meta\":"
        + "{\"io.modelcontextprotocol/clientCapabilities\":{}}}}")]
    public void A_current_request_without_its_required_fields_is_refused(string body)
    {
        McpAnswer answer = _rig.Post(body, McpWire.ModernHeaders("tools/list"));

        Assert.Equal(400, answer.Status);
        Assert.Equal(-32602, answer.ErrorCode);
    }

    [Fact]
    public void A_call_whose_id_cannot_be_written_back_shows_nothing()
    {
        string body = McpWire.LegacyBody("tools/call", McpWire.Call("show_note", ("text", "a")), id: "\"\\ud800\"");

        McpAnswer answer = _rig.Post(body, $"MCP-Protocol-Version: {McpWire.Legacy}");

        Assert.Equal(400, answer.Status);
        Assert.Equal(-32700, answer.ErrorCode);
        Assert.Null(_rig.Hub.Cues.Note);
    }

    [Theory]
    [InlineData("ping")]
    [InlineData("initialize")]
    [InlineData("subscriptions/listen")]
    [InlineData("resources/list")]
    public void A_current_request_of_an_unknown_method_gets_404(string method)
    {
        McpAnswer answer = _rig.SendModern(method);

        Assert.Equal(404, answer.Status);
        Assert.Equal(-32601, answer.ErrorCode);
    }

    [Theory]
    [InlineData("server/discover")]
    [InlineData("resources/list")]
    public void An_older_request_of_an_unknown_method_gets_the_error_in_a_reply(string method)
    {
        McpAnswer answer = _rig.SendLegacy(method);

        Assert.Equal(200, answer.Status);
        Assert.Equal(-32601, answer.ErrorCode);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("DELETE")]
    [InlineData("PUT")]
    [InlineData("OPTIONS")]
    public void Only_post_is_allowed(string method)
    {
        Assert.Equal(405, _rig.Exchange(method, string.Empty, new[] { $"MCP-Protocol-Version: {McpWire.Legacy}" }).Status);
    }

    [Theory]
    [InlineData("", -32700)]
    [InlineData("{", -32700)]
    [InlineData("\"text\"", -32600)]
    [InlineData("[{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\"}]", -32600)]
    [InlineData("[]", -32600)]
    [InlineData("{\"id\":1,\"method\":\"tools/list\"}", -32600)]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":1}", -32600)]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":1,\"result\":{}}", -32600)]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":7}", -32600)]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":null,\"method\":\"tools/list\"}", -32600)]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":true,\"method\":\"tools/list\"}", -32600)]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":{},\"method\":\"tools/list\"}", -32600)]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\",\"params\":[]}", -32600)]
    [InlineData("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"\\uD800\"}", -32700)]
    public void A_body_that_is_not_one_request_is_refused(string body, int code)
    {
        McpAnswer answer = _rig.Post(body, $"MCP-Protocol-Version: {McpWire.Legacy}");

        Assert.Equal(400, answer.Status);
        Assert.Equal(code, answer.ErrorCode);
    }

    [Theory]
    [InlineData("7")]
    [InlineData("-1")]
    [InlineData("\"discover-1\"")]
    public void The_reply_carries_the_id_as_it_was_sent(string id)
    {
        McpAnswer modern = _rig.Post(McpWire.ModernBody("tools/list", id: id), McpWire.ModernHeaders("tools/list"));
        McpAnswer legacy = _rig.Post(McpWire.LegacyBody("nothing", id: id), $"MCP-Protocol-Version: {McpWire.Legacy}");

        Assert.Equal(id, modern.Json.GetProperty("id").GetRawText());
        Assert.Equal(id, legacy.Json.GetProperty("id").GetRawText());
    }

    public static TheoryData<int, string?, string, string> Forbidden => new()
    {
        { 403, "Origin: http://evil.example", "host", "application/json" },
        { 403, null, "evil.example", "application/json" },
        { 415, null, "host", "text/plain" },
        { 401, "Authorization: Bearer wrong", "host", "application/json" }
    };

    [Theory]
    [MemberData(nameof(Forbidden))]
    public void The_endpoint_keeps_the_rules_of_the_events(int expected, string? extra, string host, string contentType)
    {
        string body = McpWire.LegacyBody("tools/list");
        string? token = expected == 401 ? null : _rig.Token;
        string head = CompanionWire.Head(
            _rig.Port, token, body.Length, path: "/mcp", host: host == "host" ? null : host,
            contentType: contentType, extra: extra == null ? Array.Empty<string>() : new[] { extra });

        McpAnswer answer = McpWire.Parse(
            CompanionWire.Exchange(_rig.Port, head, System.Text.Encoding.UTF8.GetBytes(body)));

        Assert.Equal(expected, answer.Status);
        Assert.Empty(answer.Body);
        Assert.Empty(_rig.UiQueue);
    }

    [Fact]
    public void A_body_over_64_KB_is_refused_on_the_endpoint_too()
    {
        string head = CompanionWire.Head(_rig.Port, _rig.Token, CompanionServer.MaxBodyBytes + 1, path: "/mcp");

        Assert.Equal(413, CompanionWire.Status(CompanionWire.Exchange(_rig.Port, head)));
    }

    private static void AssertTools(JsonElement result)
    {
        JsonElement[] tools = result.GetProperty("tools").EnumerateArray().ToArray();
        Assert.Equal(new[] { "set_mood", "show_note" }, tools.Select(tool => tool.GetProperty("name").GetString()));
        foreach (JsonElement tool in tools)
        {
            Assert.NotEmpty(tool.GetProperty("title").GetString()!);
            Assert.Contains("user", tool.GetProperty("description").GetString());
            JsonElement schema = tool.GetProperty("inputSchema");
            Assert.Equal("object", schema.GetProperty("type").GetString());
            Assert.False(schema.GetProperty("additionalProperties").GetBoolean());
            JsonElement hints = tool.GetProperty("annotations");
            foreach (string hint in new[] { "readOnlyHint", "destructiveHint", "idempotentHint", "openWorldHint" })
            {
                Assert.False(hints.GetProperty(hint).GetBoolean());
            }
        }

        Assert.Equal(
            new[] { "happy", "love", "celebrate", "sad", "angry", "surprised", "sleepy" },
            tools[0].GetProperty("inputSchema").GetProperty("properties").GetProperty("mood").GetProperty("enum")
                .EnumerateArray().Select(mood => mood.GetString()));
    }
}
