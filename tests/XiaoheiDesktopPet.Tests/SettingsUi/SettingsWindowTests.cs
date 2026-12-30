using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using XiaoheiDesktopPet.Audio;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using XiaoheiDesktopPet.World;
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
            string[] names = SettingsWindowTree.Descendants(window)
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
            Assert.Contains(SettingLabels.DeskZoom, names);
        });
    }

    [Fact]
    public void Controls_follow_the_store_and_write_to_it()
    {
        WithWindow((window, _, store) =>
        {
            RadioButton marimba = SettingsWindowTree.Named<RadioButton>(window, "Marimba (Nhẹ nhàng)");
            CheckBox mute = SettingsWindowTree.Named<CheckBox>(window, "Tắt tiếng cảnh báo");
            Slider volume = SettingsWindowTree.Named<Slider>(window, "Âm lượng cảnh báo");
            Button test = SettingsWindowTree.Named<Button>(window, "Nghe thử âm cảnh báo");
            Slider miniCount = SettingsWindowTree.Named<Slider>(window, "Số lượng bé nhỏ (3–12)");

            store.Update(s => s with
            {
                SoundTheme = SoundTheme.Marimba,
                AlertSound = new SoundLevel(45, true),
                MiniCount = 11
            });
            StaThread.Pump();

            Assert.True(marimba.IsChecked);
            Assert.False(SettingsWindowTree.Named<RadioButton>(window, "Soft Pop (Êm tai)").IsChecked);
            Assert.True(mute.IsChecked);
            Assert.Equal(45, volume.Value);
            Assert.False(test.IsEnabled);
            Assert.Equal(11, miniCount.Value);

            SettingsWindowTree.Named<RadioButton>(window, "Cat Chirp (Meow nhẹ)").IsChecked = true;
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
    public void The_desk_stage_is_locked_and_zoomed_from_the_window()
    {
        WithWindow((window, _, store) =>
        {
            CheckBox locked = SettingsWindowTree.Named<CheckBox>(window, SettingLabels.LockDesk);
            Slider zoom = SettingsWindowTree.Named<Slider>(window, SettingLabels.DeskZoom);
            Assert.Equal((50.0, 200.0, 100.0), (zoom.Minimum, zoom.Maximum, zoom.Value));

            locked.IsChecked = true;
            zoom.Value = 150;
            StaThread.Pump();

            Assert.True(store.Current.DeskLocked);
            Assert.Equal(150, store.Current.DeskZoom);
        });
    }

    [Fact]
    public void The_keyboard_of_the_desk_stage_is_chosen_from_the_window()
    {
        WithWindow((window, _, store) =>
        {
            Assert.True(SettingsWindowTree.Named<RadioButton>(window, SettingLabels.DeskLayout65).IsChecked);

            SettingsWindowTree.Named<RadioButton>(window, SettingLabels.DeskLayoutMacBook).IsChecked = true;
            StaThread.Pump();

            Assert.Equal(DeskLayout.MacBook, store.Current.DeskLayout);
        });
    }

    [Fact]
    public void Removing_and_restoring_a_character_pack_keeps_the_saved_skin()
    {
        WithWindow((window, model, store) =>
        {
            SettingsWindowTree.Named<RadioButton>(window, "my_pack").IsChecked = true;
            int changes = 0;
            store.Changed += (_, _) => changes++;

            PetSkin pack = _skins[1];
            _skins.RemoveAt(1);
            model.RefreshSkins();
            StaThread.Pump();

            Assert.True(SettingsWindowTree.Named<RadioButton>(window, "Tiểu Hắc").IsChecked);
            Assert.DoesNotContain(SettingsWindowTree.Descendants(window).OfType<RadioButton>(), r => Name(r) == "my_pack");

            _skins.Add(pack);
            model.RefreshSkins();
            StaThread.Pump();

            Assert.True(SettingsWindowTree.Named<RadioButton>(window, "my_pack").IsChecked);
            Assert.Equal("pack", store.Current.SkinId);
            Assert.Equal(0, changes);
        });
    }

    [Fact]
    public void Window_opens_as_resizable_master_detail_without_bottom_close_and_closes_on_escape()
    {
        WithWindow((window, _, _) =>
        {
            Assert.InRange(window.Width, 600, 940);
            Assert.InRange(window.Height, 420, 680);
            Assert.Equal(ResizeMode.CanResize, window.ResizeMode);
            Assert.DoesNotContain(
                SettingsWindowTree.Descendants(window).OfType<Button>(),
                button => Name(button) == "Đóng");

            bool closed = false;
            window.Closed += (_, _) => closed = true;
            window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, new HwndSource(0, 0, 0, 0, 0, "", IntPtr.Zero), 0, Key.Escape)
            {
                RoutedEvent = UIElement.KeyDownEvent
            });
            StaThread.Pump();

            Assert.True(closed);
        });
    }

    [Fact]
    public void Sidebar_switches_between_six_categories_while_keeping_all_pages_mounted()
    {
        WithWindow((window, _, _) =>
        {
            string[] categories =
            {
                "Ngoại hình",
                "Hiển thị & Tương tác",
                "Âm thanh",
                "Riêng tư & An toàn",
                "Trợ lý AI",
                "Dữ liệu & Hệ thống"
            };

            RadioButton[] navButtons = categories
                .Select(name => SettingsWindowTree.Named<RadioButton>(window, name))
                .ToArray();

            Assert.True(navButtons[0].IsChecked);

            navButtons[2].IsChecked = true;
            StaThread.Pump();

            // Controls from both Appearance (page 0) and Sound (page 2) remain in the logical tree.
            Slider miniCount = SettingsWindowTree.Named<Slider>(window, "Số lượng bé nhỏ (3–12)");
            Slider alertVolume = SettingsWindowTree.Named<Slider>(window, "Âm lượng cảnh báo");
            Assert.NotNull(miniCount);
            Assert.NotNull(alertVolume);

            UIElement appearancePage = SettingsWindowTree.Named<FrameworkElement>(window, "Trang: Ngoại hình");
            UIElement soundPage = SettingsWindowTree.Named<FrameworkElement>(window, "Trang: Âm thanh");
            Assert.Equal(Visibility.Collapsed, appearancePage.Visibility);
            Assert.Equal(Visibility.Visible, soundPage.Visibility);

            navButtons[5].IsChecked = true;
            StaThread.Pump();

            UIElement dataPage = SettingsWindowTree.Named<FrameworkElement>(window, "Trang: Dữ liệu & Hệ thống");
            Assert.Equal(Visibility.Collapsed, soundPage.Visibility);
            Assert.Equal(Visibility.Visible, dataPage.Visibility);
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
            var window = new SettingsWindow(model, typing, IdleCompanion.For(store));
            StaThread.Pump();

            assert(window, model, store);
        });
    }

    private static string Name(DependencyObject element) => AutomationProperties.GetName(element);
}
