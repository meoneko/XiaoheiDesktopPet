using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class WardrobeTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();
    private SettingsStore _settings;
    private readonly ManualDebounceScheduler _scheduler = new();

    public WardrobeTests()
    {
        _settings = new SettingsStore(_dataRoot.Path, _scheduler);
    }

    public void Dispose()
    {
        _settings.Dispose();
        _dataRoot.Dispose();
    }

    [Fact]
    public void Each_cat_keeps_its_own_outfit_across_cat_changes_and_restarts()
    {
        WardrobeViewModel wardrobe = Wardrobe();
        Choose(wardrobe, WardrobeSlot.Head, "Mũ đầu bếp");
        Choose(wardrobe, WardrobeSlot.Headset, "Tai nghe chơi game");
        _settings.Update(s => s with { SkinId = "calico" });
        Choose(wardrobe, WardrobeSlot.Head, "Mũ cói");

        Restart();

        Assert.Equal(new Outfit(Head: "chef-hat", Headset: "headphones"), _settings.Current.Outfits.For("xiaohei"));
        Assert.Equal(new Outfit(Head: "straw-hat"), _settings.Current.Outfits.For("calico"));
    }

    [Fact]
    public void Nothing_takes_the_item_off()
    {
        WardrobeViewModel wardrobe = Wardrobe();
        Choose(wardrobe, WardrobeSlot.Neck, "Nơ cổ nhung");

        Choose(wardrobe, WardrobeSlot.Neck, SettingLabels.WearNothing);

        Assert.Equal(new Outfit(), _settings.Current.Outfits.For("xiaohei"));
    }

    [Theory]
    [InlineData("santa-hat")]
    [InlineData("fishing-crown")]
    [InlineData("top-hat")]
    [InlineData("round-glasses")]
    [InlineData("straw-hat")]
    public void A_hand_edited_file_cannot_put_a_locked_unknown_or_misplaced_item_on_the_head(string item)
    {
        File.WriteAllText(
            Path.Combine(_dataRoot.Path, "settings.json"),
            $$$"""{"schemaVersion":1,"outfits":{"xiaohei":{"head":"{{{item}}}","face":"pixel-shades","tail":7},"calico":5}}""");

        Restart();

        Assert.Equal(
            new Outfit(Face: "pixel-shades"),
            WardrobeCatalog.Worn("xiaohei", _settings.Current.Outfits.For("xiaohei")));
    }

    [Fact]
    public void Hats_that_cut_through_the_tall_ears_are_offered_to_the_other_cats_only()
    {
        WardrobeViewModel wardrobe = Wardrobe();
        string[] onXiaohei = wardrobe.Choices(WardrobeSlot.Head).Select(choice => choice.Label).ToArray();
        _settings.Update(s => s with { SkinId = "calico" });

        Assert.Equal(new[] { SettingLabels.WearNothing, "Mầm cây may mắn", "Mũ đầu bếp" }, onXiaohei);
        Assert.Equal(8, wardrobe.Choices(WardrobeSlot.Head).Count);
    }

    [Fact]
    public void The_section_shows_locked_items_dimmed_and_follows_the_cat()
    {
        StaThread.Run(() =>
        {
            WardrobeViewModel model = Wardrobe();
            var view = new WardrobeSectionView(model);
            RadioButton[] buttons = Buttons(view);

            Assert.Equal(
                new[] { "Mũ len Giáng sinh - Sắp có", "Vương miện ngư ông - Sắp có", "Khăn len đỏ - Sắp có" },
                buttons.Where(button => !button.IsEnabled).Select(Text));

            _settings.Update(s => s with { SkinId = "calico" });
            model.Refresh();

            Assert.NotSame(buttons[0], Buttons(view)[0]);
        });
    }

    [Fact]
    public void Opening_the_wardrobe_shows_its_page_of_the_settings_window()
    {
        StaThread.Run(() =>
        {
            var skin = PetSkin.BuiltInSkins[0];
            using var model = new SettingsViewModel(
                _settings, () => new[] { skin }, () => skin, new FakeProcessStarter(), () => { });
            using var progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            var window = new SettingsWindow(model, typing, IdleCompanion.For(_settings));

            WardrobeSectionView.ShowIn(window);
            StaThread.Pump();

            StackPanel page = SettingsWindowTree.Named<StackPanel>(window, "Trang: Hiển thị & Tương tác");
            Assert.Equal(Visibility.Visible, page.Visibility);
            WardrobeSectionView section = Assert.Single(
                SettingsWindowTree.Descendants(page).OfType<WardrobeSectionView>());
            Assert.Same(window.FindResource(typeof(GroupBox)), section.Style);
        });
    }

    private static RadioButton[] Buttons(WardrobeSectionView view)
        => ((StackPanel)view.Content).Children.OfType<WrapPanel>()
            .SelectMany(row => row.Children.OfType<RadioButton>())
            .ToArray();

    private static string Text(RadioButton button) => ((TextBlock)button.Content).Text;

    private static void Choose(WardrobeViewModel wardrobe, WardrobeSlot slot, string name)
        => wardrobe.Choices(slot).Single(choice => choice.Label == name).IsChosen = true;

    private WardrobeViewModel Wardrobe()
        => new(_settings, () => PetSkin.BuiltInSkins.Single(skin => skin.Id == _settings.Current.SkinId));

    private void Restart()
    {
        Assert.True(_settings.TrySaveNow());
        _settings.Dispose();
        _settings = new SettingsStore(_dataRoot.Path, _scheduler);
    }
}
