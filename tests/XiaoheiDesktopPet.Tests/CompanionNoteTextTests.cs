using XiaoheiDesktopPet.Companion;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class CompanionNoteTextTests
{
    [Theory]
    [InlineData("một\r\nhai\nba\tbốn\u0085năm\u2028sáu\u2029bảy", "một hai ba bốn năm sáu bảy")]
    [InlineData("  a   \u3000 b  ", "a b")]
    [InlineData("a \u200B b\u202E \u2066c\0\u001B", "a b c")]
    [InlineData("Đã xong: chạy 12 test <b>đậm</b> \\n", "Đã xong: chạy 12 test <b>đậm</b> \\n")]
    public void A_note_is_one_line_of_plain_visible_text(string sent, string shown)
    {
        Assert.Equal(shown, CompanionText.Note(sent, 100));
    }

    [Fact]
    public void An_emoji_is_the_agents_own_text_and_stays()
    {
        string party = char.ConvertFromUtf32(0x1F389);

        Assert.Equal($"Xong {party}", CompanionText.Note($"Xong {party}", 100));
    }

    [Theory]
    [InlineData("abcdef", 4, "abc\u2026")]
    [InlineData("abcd", 4, "abcd")]
    [InlineData("ab\U00020BB7cd", 4, "ab\u2026")]
    [InlineData("abe\u0301cd", 4, "ab\u2026")]
    [InlineData("abc def", 5, "abc\u2026")]
    public void A_long_note_is_cut_between_whole_characters_and_says_so(string sent, int length, string shown)
    {
        Assert.Equal(shown, CompanionText.Note(sent, length));
    }

    [Fact]
    public void Accents_piled_on_one_letter_past_the_limit_leave_nothing()
    {
        Assert.Equal(string.Empty, CompanionText.Note("a" + new string('\u0301', 500), 100));
    }
}
