using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using XiaoheiDesktopPet.UI;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class SettingsWindowTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly List<PetSkin> _skins = new()
    {
        new PetSkin { Id = "xiaohei", Name = "Tiểu Hắc" },
        new PetSkin { Id = "pack", Name = "my_pack" }
    };

    public void Dispose() => _dataRoot.Dispose();

    [Fact]
    public void Every_control_has_a_screen_reader_name()
    {
        WithWindow((window, _, _) =>
        {
            string[] names = Descendants(window)
                .Where(element => element is ButtonBase or Slider or TextBox or GroupBox)
                .Select(element => UIElementAutomationPeer.CreatePeerForElement((UIElement)element).GetName())
                .ToArray();

            Assert.All(names, name => Assert.False(string.IsNullOrWhiteSpace(name)));
            Assert.Contains("my_pack", names);
            foreach (string channel in new[] { "gõ phím", "hiệu ứng", "cảnh báo" })
            {
                Assert.Contains($"Tắt tiếng {channel}", names);
                Assert.Contains($"Âm lượng {channel}", names);
            }

            Assert.Contains("Nghe thử âm cảnh báo", names);
            Assert.Contains("Số lượng bé nhỏ (3–12)", names);
            Assert.Contains("Mở thư mục", names);
            Assert.Contains("Số lần gõ phím", names);
        });
    }

    [Fact]
    public void Controls_follow_the_store_and_write_to_it()
    {
        WithWindow((window, _, store) =>
        {
            RadioButton marimba = Named<RadioButton>(window, "Marimba (Nhẹ nhàng)");
            CheckBox mute = Named<CheckBox>(window, "Tắt tiếng cảnh báo");
            Slider volume = Named<Slider>(window, "Âm lượng cảnh báo");
            Button test = Named<Button>(window, "Nghe thử âm cảnh báo");
            Slider miniCount = Named<Slider>(window, "Số lượng bé nhỏ (3–12)");

            store.Update(s => s with
            {
                SoundTheme = SoundTheme.Marimba,
                AlertSound = new SoundLevel(45, true),
                MiniCount = 11
            });
            StaThread.Pump();

            Assert.True(marimba.IsChecked);
            Assert.False(Named<RadioButton>(window, "Soft Pop (Êm tai)").IsChecked);
            Assert.True(mute.IsChecked);
            Assert.Equal(45, volume.Value);
            Assert.False(test.IsEnabled);
            Assert.Equal(11, miniCount.Value);

            Named<RadioButton>(window, "Cat Chirp (Meow nhẹ)").IsChecked = true;
            mute.IsChecked = false;
            volume.Value = 75;
            miniCount.Value = 3;
            StaThread.Pump();

            Assert.Equal(SoundTheme.CatChirp, store.Current.SoundTheme);
            Assert.Equal(new SoundLevel(75), store.Current.AlertSound);
            Assert.True(test.IsEnabled);
            Assert.Equal(3, store.Current.MiniCount);
        });
    }

    [Fact]
    public void Removing_and_restoring_a_character_pack_keeps_the_saved_skin()
    {
        WithWindow((window, model, store) =>
        {
            Named<RadioButton>(window, "my_pack").IsChecked = true;
            int changes = 0;
            store.Changed += (_, _) => changes++;

            PetSkin pack = _skins[1];
            _skins.RemoveAt(1);
            model.RefreshSkins();
            StaThread.Pump();

            Assert.True(Named<RadioButton>(window, "Tiểu Hắc").IsChecked);
            Assert.DoesNotContain(Descendants(window).OfType<RadioButton>(), r => Name(r) == "my_pack");

            _skins.Add(pack);
            model.RefreshSkins();
            StaThread.Pump();

            Assert.True(Named<RadioButton>(window, "my_pack").IsChecked);
            Assert.Equal("pack", store.Current.SkinId);
            Assert.Equal(0, changes);
        });
    }

    private void WithWindow(Action<SettingsWindow, SettingsViewModel, SettingsStore> assert)
    {
        StaThread.Run(() =>
        {
            using var store = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var model = new SettingsViewModel(
                store,
                () => _skins,
                () => _skins.FirstOrDefault(skin => skin.Id == store.Current.SkinId) ?? _skins[0],
                new FakeProcessStarter(),
                () => { });
            using var progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
            using var typing = new TypingViewModel(
                new TypingProgress(progress, new FakeTimeProvider()), progress.LoadOutcome);
            var window = new SettingsWindow(model, typing);
            StaThread.Pump();

            assert(window, model, store);
        });
    }

    private static string Name(DependencyObject element) => AutomationProperties.GetName(element);

    private static T Named<T>(DependencyObject root, string name)
        where T : DependencyObject
        => Descendants(root).OfType<T>().Single(element => Name(element) == name);

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        foreach (DependencyObject child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;
            foreach (DependencyObject descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }
}
