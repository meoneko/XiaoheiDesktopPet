using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class AppearanceAndDisplayPageTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();

    public void Dispose() => _dataRoot.Dispose();

    [Fact]
    public void Appearance_page_renders_three_column_skin_grid_with_vector_and_pack_previews()
    {
        BitmapSource packThumbnail = CreateTestThumbnail();
        var skins = new List<PetSkin>
        {
            PetSkin.BuiltInSkins[0],
            PetSkin.BuiltInSkins[2],
            new PetSkin { Id = "custom_pack", Name = "my_custom_pack" }
        };

        StaThread.Run(() =>
        {
            using var store = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var model = new SettingsViewModel(
                store,
                () => skins,
                () => skins.FirstOrDefault(s => s.Id == store.Current.SkinId) ?? skins[0],
                new FakeProcessStarter(),
                () => { },
                skinThumbnailProvider: skinId => skinId == "custom_pack" ? packThumbnail : null);
            using var progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            var window = new SettingsWindow(model, typing, IdleCompanion.For(store));
            StaThread.Pump();

            UIElement appearancePage = SettingsWindowTree.Named<FrameworkElement>(window, "Trang: Ngoại hình");
            UniformGrid skinGrid = SettingsWindowTree.Descendants(appearancePage)
                .OfType<UniformGrid>()
                .First();

            Assert.Equal(3, skinGrid.Columns);

            RadioButton[] skinCards = skinGrid.Children.OfType<RadioButton>().ToArray();
            Assert.Equal(3, skinCards.Length);
            Assert.Equal("Tiểu Hắc (Gốc)", AutomationProperties.GetName(skinCards[0]));
            Assert.Equal("Mèo Cam Mướp", AutomationProperties.GetName(skinCards[1]));
            Assert.Equal("my_custom_pack", AutomationProperties.GetName(skinCards[2]));

            // Built-in vector skins render vector shapes inside a Viewbox; pack skin renders an Image thumbnail.
            Assert.Empty(SettingsWindowTree.Descendants(skinCards[0]).OfType<Image>());
            Assert.NotEmpty(SettingsWindowTree.Descendants(skinCards[0]).OfType<Viewbox>());
            Image? packImage = SettingsWindowTree.Descendants(skinCards[2]).OfType<Image>().FirstOrDefault();
            Assert.NotNull(packImage);
            Assert.Same(packThumbnail, packImage.Source);

            skinCards[2].IsChecked = true;
            StaThread.Pump();
            Assert.Equal("custom_pack", store.Current.SkinId);
        });
    }

    [Fact]
    public void Hot_reloading_character_packs_preserves_keyboard_focus_and_saved_skin()
    {
        var skins = new List<PetSkin>
        {
            PetSkin.BuiltInSkins[0],
            PetSkin.BuiltInSkins[1],
            new PetSkin { Id = "pack_a", Name = "pack_a" }
        };

        StaThread.Run(() =>
        {
            using var store = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var model = new SettingsViewModel(
                store,
                () => skins,
                () => skins.FirstOrDefault(s => s.Id == store.Current.SkinId) ?? skins[0],
                new FakeProcessStarter(),
                () => { });
            using var progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            var window = new SettingsWindow(model, typing, IdleCompanion.For(store));
            try
            {
                window.Show();
                StaThread.Pump();

                SettingsWindowTree.Named<RadioButton>(window, "pack_a").IsChecked = true;
                RadioButton mochi = SettingsWindowTree.Named<RadioButton>(window, PetSkin.BuiltInSkins[1].Name);
                mochi.Focus();
                StaThread.Pump();

                Assert.True(mochi.IsKeyboardFocused);

                // Adding a new pack refreshes the grid while keeping focus on Mochi Trắng and saved skin pack_a.
                skins.Add(new PetSkin { Id = "pack_b", Name = "pack_b" });
                model.RefreshSkins();
                StaThread.Pump();

                RadioButton refocusedMochi = SettingsWindowTree.Named<RadioButton>(window, PetSkin.BuiltInSkins[1].Name);
                Assert.True(refocusedMochi.IsKeyboardFocused);
                Assert.True(SettingsWindowTree.Named<RadioButton>(window, "pack_a").IsChecked);
                Assert.Equal("pack_a", store.Current.SkinId);

                // Removing the focused skin falls back to focusing the currently checked skin (pack_a).
                skins.RemoveAll(s => s.Id == PetSkin.BuiltInSkins[1].Id);
                model.RefreshSkins();
                StaThread.Pump();

                Assert.True(SettingsWindowTree.Named<RadioButton>(window, "pack_a").IsKeyboardFocused);
                Assert.Equal("pack_a", store.Current.SkinId);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void Mini_count_card_syncs_slider_and_tabular_readout_with_store()
    {
        StaThread.Run(() =>
        {
            using var store = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var model = new SettingsViewModel(
                store,
                () => PetSkin.BuiltInSkins,
                () => PetSkin.BuiltInSkins[0],
                new FakeProcessStarter(),
                () => { });
            using var progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            var window = new SettingsWindow(model, typing, IdleCompanion.For(store));
            StaThread.Pump();

            UIElement appearancePage = SettingsWindowTree.Named<FrameworkElement>(window, "Trang: Ngoại hình");
            Slider slider = SettingsWindowTree.Named<Slider>(appearancePage, SettingLabels.MiniCount);

            Assert.Equal(PetSettings.MinMiniCount, slider.Minimum);
            Assert.Equal(PetSettings.MaxMiniCount, slider.Maximum);
            Assert.True(slider.IsSnapToTickEnabled);

            store.Update(s => s with { MiniCount = 9 });
            StaThread.Pump();

            Assert.Equal(9, slider.Value);
            Assert.Contains(
                SettingsWindowTree.Descendants(appearancePage).OfType<TextBlock>(),
                t => t.Text == "9 bé");

            slider.Value = 4;
            StaThread.Pump();

            Assert.Equal(4, store.Current.MiniCount);
            Assert.Contains(
                SettingsWindowTree.Descendants(appearancePage).OfType<TextBlock>(),
                t => t.Text == "4 bé");
        });
    }

    [Fact]
    public void Display_page_renders_stage_modes_illustration_cards_segmented_span_and_keyboard_toggle()
    {
        StaThread.Run(() =>
        {
            using var store = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var model = new SettingsViewModel(
                store,
                () => PetSkin.BuiltInSkins,
                () => PetSkin.BuiltInSkins[0],
                new FakeProcessStarter(),
                () => { });
            using var progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            var window = new SettingsWindow(model, typing, IdleCompanion.For(store));
            StaThread.Pump();

            StackPanel displayPage = SettingsWindowTree.Named<StackPanel>(window, "Trang: Hiển thị & Tương tác");

            // Stage Mode sits directly below the page title.
            var stages = (StackPanel)displayPage.Children[1];
            Assert.Equal(
                new[] { SettingLabels.StageModeTitle, SettingLabels.Desk, SettingLabels.Wardrobe },
                stages.Children.OfType<GroupBox>().Select(box => box.Header));

            RadioButton insideTaskbar = SettingsWindowTree.Named<RadioButton>(displayPage, SettingLabels.InsideTaskbar);
            RadioButton aboveTaskbar = SettingsWindowTree.Named<RadioButton>(displayPage, SettingLabels.AboveTaskbar);
            RadioButton glassCard = SettingsWindowTree.Named<RadioButton>(displayPage, SettingLabels.NekoGlassCard);
            RadioButton radialWheel = SettingsWindowTree.Named<RadioButton>(displayPage, SettingLabels.RadialCatWheel);
            RadioButton allScreens = SettingsWindowTree.Named<RadioButton>(displayPage, SettingLabels.AllScreens);
            RadioButton primaryScreen = SettingsWindowTree.Named<RadioButton>(displayPage, SettingLabels.PrimaryScreen);
            CheckBox keyboardReaction = SettingsWindowTree.Named<CheckBox>(displayPage, SettingLabels.KeyboardReaction);

            // Taskbar Position and Bubble Menu Style cards include vector illustrations.
            Assert.NotEmpty(SettingsWindowTree.Descendants(insideTaskbar).OfType<Viewbox>());
            Assert.NotEmpty(SettingsWindowTree.Descendants(aboveTaskbar).OfType<Viewbox>());
            Assert.NotEmpty(SettingsWindowTree.Descendants(glassCard).OfType<Viewbox>());
            Assert.NotEmpty(SettingsWindowTree.Descendants(radialWheel).OfType<Viewbox>());

            store.Update(s => s with
            {
                WalkInsideTaskbar = false,
                MenuStyle = BubbleMenuStyle.RadialCatWheel,
                SpanAllScreens = false,
                KeyboardReaction = false
            });
            StaThread.Pump();

            Assert.True(aboveTaskbar.IsChecked);
            Assert.True(radialWheel.IsChecked);
            Assert.True(primaryScreen.IsChecked);
            Assert.False(keyboardReaction.IsChecked);

            insideTaskbar.IsChecked = true;
            glassCard.IsChecked = true;
            allScreens.IsChecked = true;
            keyboardReaction.IsChecked = true;
            StaThread.Pump();

            Assert.True(store.Current.WalkInsideTaskbar);
            Assert.Equal(BubbleMenuStyle.NekoGlassCard, store.Current.MenuStyle);
            Assert.True(store.Current.SpanAllScreens);
            Assert.True(store.Current.KeyboardReaction);
        });
    }

    private static BitmapSource CreateTestThumbnail()
    {
        var pixels = new byte[] { 255, 128, 64, 255 };
        BitmapSource bitmap = BitmapSource.Create(
            1,
            1,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            pixels,
            4);
        bitmap.Freeze();
        return bitmap;
    }
}
