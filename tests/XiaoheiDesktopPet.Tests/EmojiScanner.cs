using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace XiaoheiDesktopPet.Tests;

internal static class EmojiScanner
{
    // Plain arrows (U+2190..U+21FF) are ordinary text; their emoji form is caught by the variation selector.
    private static readonly (int First, int Last)[] PictographRanges =
    {
        (0x203C, 0x203C), (0x2049, 0x2049), (0x20E3, 0x20E3), (0x2139, 0x2139),
        (0x2300, 0x23FF), (0x24C2, 0x24C2), (0x25A0, 0x25FF), (0x2600, 0x27BF),
        (0x2934, 0x2935), (0x2B00, 0x2BFF), (0x3030, 0x3030), (0x303D, 0x303D),
        (0x3297, 0x3299), (0xD83C, 0xD83E), (0xFE00, 0xFE0F), (0x1F000, 0x1FAFF),
        (0xE0020, 0xE007F)
    };

    private const int LastCodePoint = 0x10FFFF;

    private static readonly Regex CharEscape = new(
        @"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})|\\x([0-9a-fA-F]{1,4})|&#x([0-9a-fA-F]{1,6});|&#(?<decimal>[0-9]{1,7});",
        RegexOptions.Compiled);

    public static bool ContainsEmoji(string line)
    {
        string text = CharEscape.Replace(line, Decode);
        for (int i = 0; i < text.Length; i++)
        {
            int code = text[i];
            if (char.IsSurrogatePair(text, i))
            {
                code = char.ConvertToUtf32(text, i);
                i++;
            }

            if (PictographRanges.Any(range => (code >= range.First) && (code <= range.Last)))
            {
                return true;
            }
        }

        return false;
    }

    private static string Decode(Match escape)
    {
        Group digits = escape.Groups.Cast<Group>().Skip(1).First(group => group.Success);
        NumberStyles style = digits.Name == "decimal" ? NumberStyles.None : NumberStyles.HexNumber;
        int code = int.Parse(digits.Value, style, CultureInfo.InvariantCulture);
        if (code > LastCodePoint)
        {
            return escape.Value;
        }

        return code > char.MaxValue ? char.ConvertFromUtf32(code) : ((char)code).ToString();
    }
}
