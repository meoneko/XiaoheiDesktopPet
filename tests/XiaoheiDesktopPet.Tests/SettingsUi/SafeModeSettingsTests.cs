using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using XiaoheiDesktopPet.Theme;
using XiaoheiDesktopPet.Tray;
using Xunit;
using Drawing = System.Drawing;

namespace XiaoheiDesktopPet.Tests;

public sealed class SafeModeSettingsTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();

    public void Dispose() => _dataRoot.Dispose();

    [Fact]
    public void The_mode_is_off_by_default_and_for_a_file_without_the_key()
    {
        File.WriteAllText(_dataRoot.File("settings.json"), "{ \"schemaVersion\": 1 }");

        using SettingsStore store = OpenStore();

        Assert.False(store.Current.AntiCheatSafeMode);
    }

    [Fact]
    public void Switching_it_on_is_written_to_settings_json()
    {
        using (SettingsStore store = OpenStore())
        {
            store.Update(s => s with { AntiCheatSafeMode = true });
        }

        JsonNode saved = JsonNode.Parse(File.ReadAllText(_dataRoot.File("settings.json")))!;
        Assert.True((bool)saved["antiCheatSafeMode"]!);
    }

    [Fact]
    public void The_settings_switch_follows_the_store_writes_to_it_and_promises_no_compatibility()
    {
        StaThread.Run(() =>
        {
            using SettingsStore store = OpenStore();
            using var model = new SettingsViewModel(
                store, () => new[] { new PetSkin() }, () => new PetSkin(), new FakeProcessStarter(), () => { });
            using var progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            var window = new SettingsWindow(model, typing, IdleCompanion.For(store));
            CheckBox mode = SettingsWindowTree.Named<CheckBox>(window, SettingLabels.SafeModeSwitch);
            StaThread.Pump();

            Assert.False(mode.IsChecked);
            mode.IsChecked = true;
            Assert.True(store.Current.AntiCheatSafeMode);

            store.Update(s => s with { AntiCheatSafeMode = false });
            StaThread.Pump();
            Assert.False(mode.IsChecked);
            string[] texts = SettingsWindowTree.Descendants(window).OfType<TextBlock>().Select(t => t.Text).ToArray();
            const string NoPromise = "không bảo đảm tương thích với bất kỳ phần mềm anti-cheat";
            Assert.Contains(texts, text => text.Contains(NoPromise));
        });
    }

    [Fact]
    public void The_tray_icon_of_the_mode_differs_over_most_of_its_area()
    {
        using Drawing.Bitmap pet = TrayCatIcon.Draw(isSafeMode: false);
        using Drawing.Bitmap safe = TrayCatIcon.Draw(isSafeMode: true);

        int pixels = pet.Width * pet.Height;
        int changed = Enumerable.Range(0, pixels)
            .Count(i => pet.GetPixel(i % pet.Width, i / pet.Width) != safe.GetPixel(i % pet.Width, i / pet.Width));

        Assert.True(changed > pixels / 2);
    }

    [Fact]
    public void Anti_cheat_safe_mode_renders_in_a_visible_amber_warning_card()
    {
        StaThread.Run(() =>
        {
            using SettingsStore store = OpenStore();
            using var model = new SettingsViewModel(
                store, () => new[] { new PetSkin() }, () => new PetSkin(), new FakeProcessStarter(), () => { });
            using var progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            var window = new SettingsWindow(model, typing, IdleCompanion.For(store));
            StaThread.Pump();

            Border card = SettingsWindowTree.Named<Border>(window, SettingLabels.SafeMode);
            var warningBg = (SolidColorBrush)window.FindResource(FluentThemeKeys.WarningBackgroundBrush);
            var warningBorder = (SolidColorBrush)window.FindResource(FluentThemeKeys.WarningBorderBrush);

            Assert.Equal(warningBg.Color, ((SolidColorBrush)card.Background).Color);
            Assert.Equal(warningBorder.Color, ((SolidColorBrush)card.BorderBrush).Color);
            Assert.NotNull(SettingsWindowTree.Named<CheckBox>(card, SettingLabels.SafeModeSwitch));
            Assert.Contains(
                SettingsWindowTree.Descendants(card).OfType<TextBlock>(),
                block => block.Text == SettingLabels.SafeModeNote);
        });
    }

    private SettingsStore OpenStore() => new(_dataRoot.Path, new ManualDebounceScheduler());
}
