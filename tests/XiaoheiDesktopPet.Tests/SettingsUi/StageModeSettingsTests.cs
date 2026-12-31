using System;
using System.Windows.Controls;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class StageModeSettingsTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();

    public void Dispose() => _dataRoot.Dispose();

    [Fact]
    public void The_window_offers_the_three_modes_and_follows_the_store()
    {
        WithWindow((window, store) =>
        {
            Assert.True(Choice(window, SettingLabels.DesktopOnly).IsChecked);

            Choice(window, SettingLabels.DualStage).IsChecked = true;

            Assert.Equal(StageMode.DualStage, store.Current.StageMode);

            store.Update(settings => settings with { StageMode = StageMode.DeskOnly });
            StaThread.Pump();

            Assert.True(Choice(window, SettingLabels.DeskOnly).IsChecked);
        });
    }

    private static RadioButton Choice(SettingsWindow window, string label)
        => SettingsWindowTree.Named<RadioButton>(window, label);

    private void WithWindow(Action<SettingsWindow, SettingsStore> assert)
    {
        StaThread.Run(() =>
        {
            using var store = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
            var skin = new PetSkin { Id = "xiaohei", Name = "Tiểu Hắc" };
            using var model = new SettingsViewModel(
                store,
                () => new[] { skin },
                () => skin,
                new FakeProcessStarter(),
                () => { });
            using var progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            var window = new SettingsWindow(model, typing, IdleCompanion.For(store));
            StaThread.Pump();

            assert(window, store);
        });
    }
}
