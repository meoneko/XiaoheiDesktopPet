using System;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows.Controls;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class GameGuardSettingsTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();

    public void Dispose() => _dataRoot.Dispose();

    [Fact]
    public void The_guard_is_on_by_default_and_for_a_file_without_the_key()
    {
        File.WriteAllText(_dataRoot.File("settings.json"), "{ \"schemaVersion\": 1 }");

        using SettingsStore store = OpenStore();

        Assert.True(store.Current.GameGuard);
    }

    [Fact]
    public void Switching_it_off_is_written_to_settings_json_and_read_back()
    {
        using (SettingsStore store = OpenStore())
        {
            store.Update(s => s with { GameGuard = false });
        }

        JsonNode saved = JsonNode.Parse(File.ReadAllText(_dataRoot.File("settings.json")))!;
        Assert.False((bool)saved["gameGuard"]!);
        using SettingsStore reopened = OpenStore();
        Assert.False(reopened.Current.GameGuard);
    }

    [Fact]
    public void The_settings_check_box_follows_the_store_and_writes_to_it()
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
            CheckBox guard = SettingsWindowTree.Named<CheckBox>(window, SettingLabels.GameGuardSwitch);
            StaThread.Pump();

            Assert.True(guard.IsChecked);
            guard.IsChecked = false;
            Assert.False(store.Current.GameGuard);

            store.Update(s => s with { GameGuard = true });
            StaThread.Pump();
            Assert.True(guard.IsChecked);
        });
    }

    private SettingsStore OpenStore() => new(_dataRoot.Path, new ManualDebounceScheduler());
}
