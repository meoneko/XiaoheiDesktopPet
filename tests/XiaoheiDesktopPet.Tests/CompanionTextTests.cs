using XiaoheiDesktopPet.Companion;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class CompanionTextTests
{
    [Theory]
    [InlineData("a\r\nb\tc\0d\u001Be\u007Ff\u0085g", "abcdefg")]
    [InlineData("a\u2028b\u2029c", "abc")]
    [InlineData("a\u202Eb\u202Ac\u2066d\u2069e\u200Ef\u200Fg\u061Ch", "abcdefgh")]
    [InlineData("a\u200Bb\u200Cc\u200Dd\u2060e\uFEFFf\u00ADg", "abcdefg")]
    [InlineData("a\U000E0041b", "ab")]
    [InlineData("a\uD800b\uDC00c", "abc")]
    public void Characters_that_hide_or_reorder_text_are_removed(string sent, string kept)
    {
        Assert.Equal(kept, CompanionText.Clean(sent, 100));
    }

    [Theory]
    [InlineData("dự án số 1")]
    [InlineData("我的项目 \U00020BB7")]
    [InlineData("my_app-2.0 (copy)")]
    public void Ordinary_names_stay_as_they_are(string name)
    {
        Assert.Equal(name, CompanionText.Clean(name, 100));
    }

    [Fact]
    public void Cutting_a_folder_name_short_does_not_leave_a_path_step()
    {
        Assert.Equal(string.Empty, CompanionText.FolderName(".." + new string(' ', 70) + "a", 64));
    }

    [Theory]
    [InlineData("abc\U00020BB7", 4, "abc")]
    [InlineData("abce\u0301", 4, "abc")]
    [InlineData("abce\u0301", 5, "abce\u0301")]
    [InlineData("abc def", 4, "abc")]
    public void A_long_text_is_cut_between_whole_characters(string sent, int length, string kept)
    {
        Assert.Equal(kept, CompanionText.Clean(sent, length));
    }
}
