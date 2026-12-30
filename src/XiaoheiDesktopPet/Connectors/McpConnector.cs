using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Platform;

namespace XiaoheiDesktopPet.Connectors;

// The one "mcpServers" entry that lets a tool call the pet. Ours by its name, a URL on this machine and a
// header holding a token of the pet's shape, so that an old port or token can still be recognised.
public abstract class McpConnector : ToolConnector
{
    public const string EntryName = "xiaohei-desktop-pet";

    private const string ServersName = "mcpServers";
    private const string CommandName = "command";
    private const string HeadersName = "headers";
    private const string AuthorizationName = "Authorization";
    private const string Bearer = "Bearer ";

    private static readonly Regex OwnUrl = new($@"\Ahttp://127\.0\.0\.1:\d{{1,5}}{CompanionServer.McpPath}\z");
    private static readonly Regex OwnAuthorization = new($@"\A{Bearer}(?<token>[0-9A-Fa-f]{{64}})\z");

    private readonly string _dataRoot;
    private readonly Func<int> _port;

    private protected McpConnector(
        string? configDirectory,
        string configName,
        string dataRoot,
        Func<int> port,
        TimeProvider time,
        Func<string, string?>? linkTarget)
        : base(configDirectory, configName, string.Empty, time, linkTarget)
    {
        _dataRoot = dataRoot;
        _port = port;
    }

    // Nothing is started, so how the pet itself runs does not matter.
    protected override bool CanBeCommand => true;

    // The first one is written.
    private protected abstract IReadOnlyList<string> UrlKeys { get; }

    private protected virtual bool TreatsBlankAsEmpty => false;

    private protected abstract JsonObject NewEntry(string url, JsonObject headers);

    private protected virtual bool HasOwnType(string? type) => true;

    private protected virtual bool IsDisabled(JsonElement entry) => false;

    private string Url => $"http://127.0.0.1:{_port()}{CompanionServer.McpPath}";

    protected override ConnectorSnapshot Describe(byte[] content, Version? version)
    {
        (JsonText text, _, JsonSpan? entry) = Locate(content);
        if (entry == null)
        {
            return new ConnectorSnapshot(ConnectorState.NotConnected);
        }

        if (ReadOwn(text, entry) is not OwnEntry own)
        {
            return new ConnectorSnapshot(ConnectorState.NameTaken);
        }

        bool hasOtherToken = own.Token != CompanionToken.TryRead(_dataRoot);
        bool isCurrent = (own.Url == Url) && !hasOtherToken;
        return new ConnectorSnapshot(isCurrent ? ConnectorState.Connected : ConnectorState.OutOfDate)
        {
            HasOwnEntries = true,
            HasOtherToken = hasOtherToken,
            HooksDisabled = IsDisabled(text.Value(entry))
        };
    }

    protected override byte[] Connected(byte[] content, Version? version)
        => Added(
            content,
            Url,
            CompanionToken.LoadOrCreate(_dataRoot) ?? throw new IOException("No token."));

    protected override bool HasOwn(byte[] content)
    {
        (JsonText text, _, JsonSpan? entry) = Locate(content);
        return (entry != null) && (ReadOwn(text, entry) != null);
    }

    // Built from the port and token that are in the file, which may not be today's.
    protected override bool IsConnectingOf(byte[] original, byte[] connected)
    {
        (JsonText text, _, JsonSpan? entry) = Locate(connected);
        if ((entry == null) || (ReadOwn(text, entry) is not OwnEntry own))
        {
            return false;
        }

        try
        {
            return Added(original, own.Url, own.Token).AsSpan().SequenceEqual(connected);
        }
        catch (Exception exception) when (exception is InvalidDataException or NameTakenException)
        {
            return false;
        }
    }

    protected override byte[] Removed(byte[] content, byte[]? before)
    {
        (JsonText text, JsonSpan? servers, JsonSpan? entry) = Locate(content);
        if ((servers == null) || (entry == null))
        {
            return content;
        }

        byte[] removed = text.Remove(servers, servers.MemberIndex(EntryName));
        if ((before != null) && (Locate(before).Servers != null))
        {
            return removed;
        }

        JsonText after = JsonText.Parse(removed);
        return after.Root.Member(ServersName)!.Items.Count > 0
            ? removed
            : after.Remove(after.Root, after.Root.MemberIndex(ServersName));
    }

    private byte[] Added(byte[] content, string url, string token)
    {
        (JsonText text, JsonSpan? servers, JsonSpan? entry) = Locate(content);
        var headers = new JsonObject { [AuthorizationName] = Bearer + token };
        if (servers == null)
        {
            var list = new JsonObject { [EntryName] = NewEntry(url, headers) };
            return text.Append(text.Root, ServersName, list);
        }

        if (entry == null)
        {
            return text.Append(servers, EntryName, NewEntry(url, headers));
        }

        OwnEntry own = ReadOwn(text, entry) ?? throw new NameTakenException();
        byte[] next = content;
        if (own.Url != url)
        {
            next = text.Replace(own.UrlSpan, JsonValue.Create(url));
        }

        if (own.Token != token)
        {
            JsonText moved = JsonText.Parse(next);
            JsonSpan current = moved.Root.Member(ServersName)!.Member(EntryName)!;
            next = moved.Replace(ReadOwn(moved, current)!.AuthorizationSpan, JsonValue.Create(Bearer + token));
        }

        return next;
    }

    private (JsonText Text, JsonSpan? Servers, JsonSpan? Entry) Locate(byte[] content)
    {
        bool isBlank = TreatsBlankAsEmpty && content.All(value => char.IsWhiteSpace((char)value));
        JsonText text = JsonText.Parse(isBlank ? NothingYet : content);
        if (text.Root.Kind != JsonValueKind.Object)
        {
            throw new InvalidDataException("The file is not an object.");
        }

        JsonSpan? servers = text.Root.Member(ServersName);
        if ((servers != null) && (servers.Kind != JsonValueKind.Object))
        {
            throw new InvalidDataException($"\"{ServersName}\" is not an object.");
        }

        return (text, servers, servers?.Member(EntryName));
    }

    // Null when the entry is someone else's.
    private OwnEntry? ReadOwn(JsonText text, JsonSpan entry)
    {
        if ((entry.Kind != JsonValueKind.Object)
            || (entry.Member(CommandName) != null)
            || !HasOwnType(TextOf(text, entry.Member("type"))))
        {
            return null;
        }

        JsonSpan[] urls = UrlKeys.Select(entry.Member).OfType<JsonSpan>().ToArray();
        JsonSpan? headers = entry.Member(HeadersName);
        JsonSpan? authorization = headers?.Kind == JsonValueKind.Object ? headers.Member(AuthorizationName) : null;
        if ((urls.Length != 1) || (authorization == null))
        {
            return null;
        }

        string? url = TextOf(text, urls[0]);
        Match header = OwnAuthorization.Match(TextOf(text, authorization) ?? string.Empty);
        return (url != null) && OwnUrl.IsMatch(url) && header.Success
            ? new OwnEntry(urls[0], url, authorization, header.Groups["token"].Value)
            : null;
    }

    private static string? TextOf(JsonText text, JsonSpan? span)
    {
        if (span?.Kind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return text.Value(span).GetString();
        }
        catch (InvalidOperationException)
        {
            // Half of a surrogate pair.
            return null;
        }
    }

    private sealed record OwnEntry(JsonSpan UrlSpan, string Url, JsonSpan AuthorizationSpan, string Token);
}
