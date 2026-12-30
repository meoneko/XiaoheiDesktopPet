using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;

namespace XiaoheiDesktopPet.Connectors;

// Adds to and takes from a JSON text in place: parsing and writing it again would change the user's spacing,
// escapes and numbers. Each edit returns the new bytes, to be parsed again for the next one.
internal sealed class JsonText
{
    private const string DefaultIndent = "  ";
    // The most the serializer can write.
    private const int MaxIndent = 127;

    private readonly byte[] _content;
    private readonly string _newLine;
    private readonly string _indent;
    private readonly bool _isOneLine;

    public JsonSpan Root { get; }

    private JsonText(byte[] content, JsonSpan root)
    {
        _content = content;
        Root = root;
        _newLine = content.AsSpan().IndexOf("\r\n"u8) >= 0 ? "\r\n" : "\n";
        _isOneLine = (root.Items.Count > 0) && (content.AsSpan(root.Start, root.End - root.Start).IndexOf((byte)'\n') < 0);
        string lead = root.Items.Count > 0 ? Lead(root.Items[0]) : string.Empty;
        string firstIndent = lead[(lead.LastIndexOf('\n') + 1)..];
        bool isUsable = lead.Contains('\n')
            && (firstIndent.Length is > 0 and <= MaxIndent)
            && (firstIndent.AsSpan().IndexOfAnyExcept(' ', '\t') < 0);
        _indent = isUsable ? firstIndent : DefaultIndent;
    }

    // Strict JSON as the agents themselves read it: no comments, no trailing commas.
    public static JsonText Parse(byte[] content)
    {
        int skipped = content.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;
        if (!Utf8.IsValid(content.AsSpan(skipped)))
        {
            throw new JsonException("The text is not UTF-8.");
        }

        var reader = new Utf8JsonReader(content.AsSpan(skipped));
        try
        {
            reader.Read();
            JsonSpan root = ReadValue(ref reader, skipped, name: string.Empty, (int)reader.TokenStartIndex + skipped);
            // Throws when anything but space follows.
            reader.Read();
            return new JsonText(content, root);
        }
        catch (InvalidOperationException exception)
        {
            // A name holding half of a surrogate pair.
            throw new JsonException(exception.Message, exception);
        }
    }

    public JsonElement Value(JsonSpan span)
    {
        using JsonDocument document = JsonDocument.Parse(_content.AsMemory(span.Start, span.End - span.Start));
        return document.RootElement.Clone();
    }

    // Spaced as the item before it is.
    public byte[] Append(JsonSpan container, string? name, JsonNode value)
    {
        if (container.Items.Count > 0)
        {
            JsonSpan last = container.Items[^1];
            string lead = Lead(last);
            int line = lead.LastIndexOf('\n');
            string? indent = line < 0 ? null : lead[(line + 1)..];
            string separator = indent == null ? lead : _newLine + indent;
            return Splice(last.End, last.End, "," + separator + Write(name, value, indent));
        }

        char open = (char)_content[container.Start];
        char close = (char)_content[container.End - 1];
        if (_isOneLine)
        {
            return Splice(container.Start, container.End, $"{open}{Write(name, value, null)}{close}");
        }

        string outer = LineIndent(container.Start);
        string inner = outer + _indent;
        return Splice(
            container.Start,
            container.End,
            $"{open}{_newLine}{inner}{Write(name, value, inner)}{_newLine}{outer}{close}");
    }

    // The exact reverse of Append; a container left without items is closed up.
    public byte[] Remove(JsonSpan container, int index)
    {
        List<JsonSpan> items = container.Items;
        if (items.Count == 1)
        {
            return Splice(container.Start + 1, container.End - 1, string.Empty);
        }

        return index < items.Count - 1
            ? Splice(items[index].ItemStart, items[index + 1].ItemStart, string.Empty)
            : Splice(items[index - 1].End, items[index].End, string.Empty);
    }

    public byte[] Replace(JsonSpan span, JsonNode value) => Splice(span.Start, span.End, Write(null, value, null));

    private static JsonSpan ReadValue(ref Utf8JsonReader reader, int skipped, string name, int itemStart)
    {
        var span = new JsonSpan
        {
            Kind = KindOf(reader.TokenType),
            Start = (int)reader.TokenStartIndex + skipped,
            ItemStart = itemStart,
            Name = name
        };
        if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
        {
            while (reader.Read() && reader.TokenType is not (JsonTokenType.EndObject or JsonTokenType.EndArray))
            {
                int start = (int)reader.TokenStartIndex + skipped;
                string member = string.Empty;
                if (reader.TokenType == JsonTokenType.PropertyName)
                {
                    member = reader.GetString() ?? string.Empty;
                    reader.Read();
                }

                span.Items.Add(ReadValue(ref reader, skipped, member, start));
            }
        }

        span.End = (int)reader.BytesConsumed + skipped;
        return span;
    }

    private static JsonValueKind KindOf(JsonTokenType token) => token switch
    {
        JsonTokenType.StartObject => JsonValueKind.Object,
        JsonTokenType.StartArray => JsonValueKind.Array,
        JsonTokenType.String => JsonValueKind.String,
        JsonTokenType.Number => JsonValueKind.Number,
        JsonTokenType.True => JsonValueKind.True,
        JsonTokenType.False => JsonValueKind.False,
        _ => JsonValueKind.Null
    };

    private string Lead(JsonSpan item)
    {
        int from = item.ItemStart;
        while ((from > 0) && (_content[from - 1] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n'))
        {
            from--;
        }

        return Encoding.UTF8.GetString(_content, from, item.ItemStart - from);
    }

    private string LineIndent(int position)
    {
        int line = _content.AsSpan(0, position).LastIndexOf((byte)'\n') + 1;
        int end = line;
        while (_content[end] is (byte)' ' or (byte)'\t')
        {
            end++;
        }

        return Encoding.UTF8.GetString(_content, line, end - line);
    }

    // A null indent writes on one line.
    private string Write(string? name, JsonNode value, string? indent)
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = indent != null,
            IndentCharacter = _indent[0],
            IndentSize = _indent.Length,
            NewLine = _newLine,
            // Vietnamese stays readable. Only JSON is written, never a web page.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        string text = value.ToJsonString(options);
        if (indent != null)
        {
            text = text.Replace(_newLine, _newLine + indent);
        }

        if (name == null)
        {
            return text;
        }

        return JsonValue.Create(name).ToJsonString(options) + (indent == null ? ":" : ": ") + text;
    }

    private byte[] Splice(int from, int to, string text)
        => [.. _content.AsSpan(0, from), .. Encoding.UTF8.GetBytes(text), .. _content.AsSpan(to)];
}
