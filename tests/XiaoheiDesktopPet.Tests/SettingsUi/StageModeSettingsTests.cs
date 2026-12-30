using System;
using System.Linq;
using System.Windows.Controls;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class StageModeSettingsTests : IDisposable
{
    private const int Windows10Build = 19045;
    private const int Windows11Build = 22000;

    private readonly TemporaryDirectory _dataRoot = new();

    public void Dispose() => _dataRoot.Dispose();

    [Fact]
    public void The_window_offers_the_three_modes_and_follows_the_store()
    {
        WithWindow(Windows10Build, (window, store) =>
        {
            Assert.True(Choice(window, SettingLabels.DesktopOnly).IsChecked);

            Choice(window, SettingLabels.DualStage).IsChecked = true;

            Assert.Equal(StageMode.DualStage, store.Current.StageMode);

            store.Update(settings => settings with { StageMode = StageMode.DeskOnly });
            StaThread.Pump();

            Assert.True(Choice(window, SettingLabels.DeskOnly).IsChecked);
        });
    }

    [Theory]
    [InlineData(Windows10Build, false)]
    [InlineData(Windows11Build, true)]
    public void Only_on_windows_11_it_says_the_3d_cat_has_not_been_tried_there(int build, bool isSaid)
    {
        WithWindow(build, (window, _) =>
        {
            bool isShown = SettingsWindowTree.Descendants(window)
                .OfType<TextBlock>()
                .Any(text => text.Text == SettingLabels.DeskUntriedOnWindows11);

            Assert.Equal(isSaid, isShown);
        });
    }

    private static RadioButton Choice(SettingsWindow window, string label)
        => SettingsWindowTree.Named<RadioButton>(window, label);

    private void WithWindow(int windowsBuild, Action<SettingsWindow, SettingsStore> assert)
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
                () => { },
                new Version(10, 0, windowsBuild));
            using var progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            var window = new SettingsWindow(model, typing, IdleCompanion.For(store));
            StaThread.Pump();

            assert(window, store);
        });
    }
}
