using System.Globalization;
using System.Text;

namespace XiaoheiDesktopPet.Companion;

public static class CompanionText
{
    private static readonly char[] PathMarks = { '\\', '/', ':' };

    public static string Clean(string text, int maxLength) => Shorten(Visible(text), maxLength);

    // A name, never a path, whatever the caller sends.
    public static string FolderName(string text, int maxLength)
    {
        string[] parts = Visible(text).Split(
            PathMarks, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        // Checked after cutting, which can leave two dots of a longer name.
        string name = parts.Length == 0 ? string.Empty : Shorten(parts[^1], maxLength);
        return name is "." or ".." ? string.Empty : name;
    }

    // Line breaks and other spaces become one space, and a cut says so.
    public static string Note(string text, int maxLength)
    {
        var spaced = new StringBuilder(text.Length);
        foreach (char unit in text)
        {
            spaced.Append(char.IsWhiteSpace(unit) ? ' ' : unit);
        }

        string line = string.Join(' ', Visible(spaced.ToString()).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (line.Length <= maxLength)
        {
            return line;
        }

        string cut = Shorten(line, maxLength - 1);
        return cut.Length == 0 ? cut : cut + "\u2026";
    }

    // Drops what can hide, reorder or break a line: controls, direction marks, zero width and half characters.
    private static string Visible(string text)
    {
        var visible = new StringBuilder(text.Length);
        Span<char> units = stackalloc char[2];
        // Half of a surrogate pair is enumerated as the replacement character.
        foreach (Rune rune in text.EnumerateRunes())
        {
            UnicodeCategory category = Rune.GetUnicodeCategory(rune);
            bool isHidden = category is UnicodeCategory.Control or UnicodeCategory.Format
                or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
            if (!isHidden && (rune != Rune.ReplacementChar))
            {
                visible.Append(units[..rune.EncodeToUtf16(units)]);
            }
        }

        return visible.ToString().Trim();
    }

    // Cut between what a reader sees as characters, so no accent or surrogate pair is left half.
    private static string Shorten(string text, int maxLength)
    {
        int end = 0;
        while (end < text.Length)
        {
            int next = end + StringInfo.GetNextTextElementLength(text.AsSpan(end));
            if (next > maxLength)
            {
                break;
            }

            end = next;
        }

        return text[..end].TrimEnd();
    }
}
