using System.Windows.Controls;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class SettingsSearchIndexTests
{
    [Theory]
    [InlineData("Mật khẩu", "mat khau")]
    [InlineData("Đổi Skin / Màu lông", "doi skin / mau long")]
    [InlineData("Âm lượng & Nghe thử", "am luong & nghe thu")]
    [InlineData("  Trợ lý AI  ", "tro ly ai")]
    public void Normalize_strips_vietnamese_diacritics_and_converts_d_stroke(string input, string expected)
    {
        Assert.Equal(expected, SettingsSearchIndex.Normalize(input));
    }

    [Theory]
    [InlineData("mat khau", SettingsCategory.PrivacyAndSafety)]
    [InlineData("anti-cheat", SettingsCategory.PrivacyAndSafety)]
    [InlineData("port", SettingsCategory.AiCompanion)]
    [InlineData("taskbar", SettingsCategory.DisplayAndInteraction)]
    [InlineData("am luong", SettingsCategory.Sound)]
    public void Search_matches_vietnamese_keywords_without_diacritics(string query, SettingsCategory expectedCategory)
    {
        var index = new SettingsSearchIndex();
        index.Register(new SettingsSearchEntry(
            "Vị trí trên thanh Taskbar",
            SettingLabels.CategoryDisplayAndInteraction,
            SettingsCategory.DisplayAndInteraction,
            "taskbar thanh tac vu ngoi dung mep tren",
            () => null));
        index.Register(new SettingsSearchEntry(
            "Âm lượng & Nghe thử cảnh báo",
            SettingLabels.CategorySound,
            SettingsCategory.Sound,
            "am luong tat tieng mute nghe thu canh bao hieu ung",
            () => null));
        index.Register(new SettingsSearchEntry(
            "Che mắt mèo (lá chắn riêng tư)",
            SettingLabels.CategoryPrivacyAndSafety,
            SettingsCategory.PrivacyAndSafety,
            "che mat la chan rieng tu mat khau password",
            () => null));
        index.Register(new SettingsSearchEntry(
            "Chế độ an toàn Anti-Cheat",
            SettingLabels.CategoryPrivacyAndSafety,
            SettingsCategory.PrivacyAndSafety,
            "anti-cheat safe mode an meo game chong gian lan",
            () => null));
        index.Register(new SettingsSearchEntry(
            "Máy chủ Trợ lý AI & Cổng (Port)",
            SettingLabels.CategoryAiCompanion,
            SettingsCategory.AiCompanion,
            "tro ly ai companion server cong port chuong",
            () => null));

        var hits = index.Search(query);

        Assert.NotEmpty(hits);
        Assert.Contains(hits, hit => hit.Category == expectedCategory);
    }

    [Fact]
    public void Search_returns_empty_for_blank_query_or_unmatched_text()
    {
        var index = new SettingsSearchIndex();
        index.Register(new SettingsSearchEntry(
            "Đổi Skin / Màu lông",
            SettingLabels.CategoryAppearance,
            SettingsCategory.Appearance,
            "skin mau long",
            () => null));

        Assert.Empty(index.Search("   "));
        Assert.Empty(index.Search("khong-ton-tai-xyz"));
    }
}
