using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using XiaoheiDesktopPet.Audio;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class SoundPageTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly List<PetSkin> _skins = new()
    {
        new PetSkin { Id = "xiaohei", Name = "Tiểu Hắc" }
    };

    public void Dispose() => _dataRoot.Dispose();

    [Fact]
    public void Sound_theme_renders_as_three_horizontal_cards_and_syncs_with_store()
    {
        WithWindow((window, store, _) =>
        {
            SettingsWindowTree.Named<RadioButton>(window, SettingLabels.CategorySound).IsChecked = true;
            StaThread.Pump();

            FrameworkElement soundPage = SettingsWindowTree.Named<FrameworkElement>(
                window,
                $"Trang: {SettingLabels.CategorySound}");
            GroupBox themeCard = SettingsWindowTree.Descendants(soundPage)
                .OfType<GroupBox>()
                .Single(box => Equals(box.Header, SettingLabels.SoundTheme));

            UniformGrid grid = SettingsWindowTree.Descendants(themeCard)
                .OfType<UniformGrid>()
                .Single();
            Assert.Equal(3, grid.Columns);

            RadioButton softPop = SettingsWindowTree.Named<RadioButton>(grid, SettingLabels.SoftPop);
            RadioButton marimba = SettingsWindowTree.Named<RadioButton>(grid, SettingLabels.Marimba);
            RadioButton catChirp = SettingsWindowTree.Named<RadioButton>(grid, SettingLabels.CatChirp);

            Assert.True(softPop.IsChecked);

            store.Update(s => s with { SoundTheme = SoundTheme.Marimba });
            StaThread.Pump();
            Assert.True(marimba.IsChecked);

            catChirp.IsChecked = true;
            StaThread.Pump();
            Assert.Equal(SoundTheme.CatChirp, store.Current.SoundTheme);
        });
    }

    [Fact]
    public void Volume_mixer_renders_three_compact_single_row_channels_with_mute_slider_and_percent()
    {
        WithWindow((window, store, _) =>
        {
            SettingsWindowTree.Named<RadioButton>(window, SettingLabels.CategorySound).IsChecked = true;
            StaThread.Pump();

            FrameworkElement soundPage = SettingsWindowTree.Named<FrameworkElement>(
                window,
                $"Trang: {SettingLabels.CategorySound}");
            GroupBox mixerCard = SettingsWindowTree.Descendants(soundPage)
                .OfType<GroupBox>()
                .Single(box => Equals(box.Header, SettingLabels.ChannelVolumes));

            foreach (string channel in new[]
                     {
                         SettingLabels.TypingChannel,
                         SettingLabels.EffectsChannel,
                         SettingLabels.AlertChannel
                     })
            {
                CheckBox mute = SettingsWindowTree.Named<CheckBox>(mixerCard, SettingLabels.MuteChannel(channel));
                Slider slider = SettingsWindowTree.Named<Slider>(mixerCard, SettingLabels.VolumeOfChannel(channel));

                Assert.IsType<Grid>(mute.Parent);
                Grid row = (Grid)mute.Parent;
                Assert.Same(row, slider.Parent);
                Assert.Equal(4, row.ColumnDefinitions.Count);
                Assert.Contains(
                    row.Children.OfType<TextBlock>(),
                    tb => tb.Text == "100%");
            }

            CheckBox typingMute = SettingsWindowTree.Named<CheckBox>(
                mixerCard,
                SettingLabels.MuteChannel(SettingLabels.TypingChannel));
            Slider typingSlider = SettingsWindowTree.Named<Slider>(
                mixerCard,
                SettingLabels.VolumeOfChannel(SettingLabels.TypingChannel));

            typingMute.IsChecked = true;
            typingSlider.Value = 35;
            StaThread.Pump();

            Assert.Equal(new SoundLevel(35, true), store.Current.TypingSound);
            Grid typingRow = (Grid)typingMute.Parent;
            Assert.Contains(typingRow.Children.OfType<TextBlock>(), tb => tb.Text == "35%");
        });
    }

    [Fact]
    public void Alert_test_footer_disables_button_and_announces_blocker_when_muted_or_zero()
    {
        WithWindow((window, store, tracker) =>
        {
            SettingsWindowTree.Named<RadioButton>(window, SettingLabels.CategorySound).IsChecked = true;
            StaThread.Pump();

            FrameworkElement soundPage = SettingsWindowTree.Named<FrameworkElement>(
                window,
                $"Trang: {SettingLabels.CategorySound}");
            GroupBox mixerCard = SettingsWindowTree.Descendants(soundPage)
                .OfType<GroupBox>()
                .Single(box => Equals(box.Header, SettingLabels.ChannelVolumes));

            Button testButton = SettingsWindowTree.Named<Button>(mixerCard, SettingLabels.TestAlertName);
            TextBlock liveReason = SettingsWindowTree.Descendants(mixerCard)
                .OfType<TextBlock>()
                .Single(tb => AutomationProperties.GetLiveSetting(tb) == AutomationLiveSetting.Polite);

            Assert.True(testButton.IsEnabled);
            Assert.Equal(SettingLabels.AlertTestDescription, liveReason.Text);
            Assert.Equal(Visibility.Visible, liveReason.Visibility);

            testButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.Equal(1, tracker.AlertPlays);

            store.Update(s => s with { AlertSound = new SoundLevel(50, true) });
            StaThread.Pump();
            Assert.False(testButton.IsEnabled);
            Assert.Equal(SettingLabels.AlertIsMuted, liveReason.Text);
            Assert.Equal(Visibility.Visible, liveReason.Visibility);

            store.Update(s => s with { AlertSound = new SoundLevel(0, false) });
            StaThread.Pump();
            Assert.False(testButton.IsEnabled);
            Assert.Equal(SettingLabels.AlertVolumeIsZero, liveReason.Text);
            Assert.Equal(Visibility.Visible, liveReason.Visibility);

            store.Update(s => s with { AlertSound = new SoundLevel(80, false) });
            StaThread.Pump();
            Assert.True(testButton.IsEnabled);
            Assert.Equal(SettingLabels.AlertTestDescription, liveReason.Text);
        });
    }

    private void WithWindow(Action<SettingsWindow, SettingsStore, ActionTracker> assert)
    {
        StaThread.Run(() =>
        {
            var tracker = new ActionTracker();
            using var store = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var model = new SettingsViewModel(
                store,
                () => _skins,
                () => _skins[0],
                new FakeProcessStarter(),
                tracker.RecordAlert);
            using var progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            var window = new SettingsWindow(model, typing, IdleCompanion.For(store));
            StaThread.Pump();

            assert(window, store, tracker);
        });
    }

    private sealed class ActionTracker
    {
        public int AlertPlays { get; private set; }

        public void RecordAlert() => AlertPlays++;
    }
}
