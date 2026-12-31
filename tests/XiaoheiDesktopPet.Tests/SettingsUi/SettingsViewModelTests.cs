using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XiaoheiDesktopPet.Audio;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class SettingsViewModelTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly FakeProcessStarter _processStarter = new();
    private readonly List<PetSkin> _skins = new()
    {
        new PetSkin { Id = "xiaohei", Name = "Tiểu Hắc" },
        new PetSkin { Id = "mochi", Name = "Mochi" }
    };
    private readonly SettingsStore _store;
    private int _storeChanges;
    private int _alertsPlayed;

    public SettingsViewModelTests()
    {
        _store = OpenStore();
        _store.Changed += (_, _) => _storeChanges++;
    }

    public void Dispose()
    {
        _store.Dispose();
        _dataRoot.Dispose();
    }

    [Fact]
    public void Every_preference_is_shown_as_saved()
    {
        _store.Update(_ => new PetSettings
        {
            SkinId = "mochi",
            MiniCount = 9,
            SoundTheme = SoundTheme.Marimba,
            TypingSound = new SoundLevel(20, true),
            EffectsSound = new SoundLevel(60),
            AlertSound = new SoundLevel(80),
            KeyboardReaction = false,
            MenuStyle = BubbleMenuStyle.RadialCatWheel,
            SpanAllScreens = false,
            WalkInsideTaskbar = false
        });

        using SettingsViewModel viewModel = OpenViewModel();

        Assert.Equal("Mochi", Chosen(viewModel.Skins));
        Assert.Equal(9, viewModel.MiniCount);
        Assert.Equal("9 bé", viewModel.MiniCountText);
        Assert.Equal("Marimba (Nhẹ nhàng)", Chosen(viewModel.SoundThemes));
        Assert.Equal(
            new[] { "20% True", "60% False", "80% False" },
            viewModel.Channels.Select(channel => $"{channel.VolumeText} {channel.Muted}"));
        Assert.False(viewModel.KeyboardReaction);
        Assert.Equal("Vòng tròn game (Radial Cat Wheel)", Chosen(viewModel.MenuStyles));
        Assert.Equal("Chỉ màn hình chính", Chosen(viewModel.ScreenSpans));
        Assert.Equal("Đứng mép trên thanh Taskbar", Chosen(viewModel.TaskbarPositions));
    }

    [Fact]
    public void Every_control_writes_straight_to_the_store()
    {
        using SettingsViewModel viewModel = OpenViewModel();

        viewModel.Skins[1].IsChosen = true;
        viewModel.MiniCount = 4;
        viewModel.SoundThemes[2].IsChosen = true;
        viewModel.Channels[0].Muted = true;
        viewModel.Channels[1].Volume = 35;
        viewModel.Channels[2].Volume = 70;
        viewModel.KeyboardReaction = false;
        viewModel.MenuStyles[1].IsChosen = true;
        viewModel.ScreenSpans[1].IsChosen = true;
        viewModel.TaskbarPositions[1].IsChosen = true;

        var expected = new PetSettings
        {
            SkinId = "mochi",
            MiniCount = 4,
            SoundTheme = SoundTheme.CatChirp,
            TypingSound = new SoundLevel(100, true),
            EffectsSound = new SoundLevel(35),
            AlertSound = new SoundLevel(70),
            KeyboardReaction = false,
            MenuStyle = BubbleMenuStyle.RadialCatWheel,
            SpanAllScreens = false,
            WalkInsideTaskbar = false
        };
        Assert.Equal(expected, _store.Current);
    }

    [Fact]
    public void A_theme_chosen_while_typing_is_muted_stays_muted()
    {
        _store.Update(settings => settings.WithTypingAndEffectsMuted(true));
        using SettingsViewModel viewModel = OpenViewModel();

        viewModel.SoundThemes[1].IsChosen = true;

        Assert.Equal(SoundTheme.Marimba, _store.Current.SoundTheme);
        Assert.True(_store.Current.TypingAndEffectsMuted);
    }

    [Fact]
    public void The_alert_can_be_tried_and_moving_a_volume_plays_nothing()
    {
        using SettingsViewModel viewModel = OpenViewModel();

        for (int volume = 100; volume >= 40; volume -= 5)
        {
            viewModel.Channels[2].Volume = volume;
        }

        Assert.Equal(0, _alertsPlayed);
        viewModel.TestAlert();
        Assert.Equal(1, _alertsPlayed);
        Assert.Null(viewModel.AlertTestBlocker);
    }

    [Theory]
    [InlineData(true, 100, "Cảnh báo đang tắt tiếng")]
    [InlineData(false, 0, "Âm lượng cảnh báo đang là 0%")]
    public void A_silent_alert_cannot_be_tried_and_says_why(bool muted, int volume, string reason)
    {
        _store.Update(settings => settings with { AlertSound = new SoundLevel(volume, muted) });
        using SettingsViewModel viewModel = OpenViewModel();

        viewModel.TestAlert();

        Assert.False(viewModel.CanTestAlert);
        Assert.True(viewModel.IsAlertTestBlocked);
        Assert.StartsWith(reason, viewModel.AlertTestBlocker);
        Assert.Equal(0, _alertsPlayed);
    }

    [Fact]
    public void A_change_made_elsewhere_reaches_the_window_without_a_second_update()
    {
        using SettingsViewModel viewModel = OpenViewModel();
        var announced = new List<string?>();
        viewModel.PropertyChanged += (_, e) => announced.Add(e.PropertyName);
        var menuStyleAnnounced = 0;
        viewModel.MenuStyles[1].PropertyChanged += (_, _) => menuStyleAnnounced++;

        _store.Update(settings => settings with { MiniCount = 8, MenuStyle = BubbleMenuStyle.RadialCatWheel });

        Assert.Contains(nameof(SettingsViewModel.MiniCount), announced);
        Assert.Contains(nameof(SettingsViewModel.MiniCountText), announced);
        Assert.Contains(nameof(SettingsViewModel.CanTestAlert), announced);
        Assert.Contains(nameof(SettingsViewModel.KeyboardReaction), announced);
        Assert.Equal(1, menuStyleAnnounced);
        Assert.True(viewModel.MenuStyles[1].IsChosen);
        Assert.Equal(1, _storeChanges);
    }

    [Fact]
    public void A_saved_skin_that_is_gone_marks_the_one_on_screen_and_stays_saved()
    {
        _store.Update(settings => settings with { SkinId = "removed-pack" });

        using SettingsViewModel viewModel = OpenViewModel();
        viewModel.Skins[0].IsChosen = true;
        viewModel.Skins[1].IsChosen = false;

        Assert.Equal("Tiểu Hắc", Chosen(viewModel.Skins));
        Assert.Equal("removed-pack", _store.Current.SkinId);
    }

    [Fact]
    public void Character_packs_added_or_removed_change_the_skin_list()
    {
        _store.Update(settings => settings with { SkinId = "pack" });
        using SettingsViewModel viewModel = OpenViewModel();
        var announced = new List<string?>();
        viewModel.PropertyChanged += (_, e) => announced.Add(e.PropertyName);

        _skins.Add(new PetSkin { Id = "pack", Name = "Gói mới" });
        viewModel.RefreshSkins();

        Assert.Equal(new[] { "Tiểu Hắc", "Mochi", "Gói mới" }, viewModel.Skins.Select(skin => skin.Label));
        Assert.Equal("Gói mới", Chosen(viewModel.Skins));
        Assert.Equal(new[] { nameof(SettingsViewModel.Skins) }, announced);

        _skins.RemoveAt(2);
        viewModel.RefreshSkins();

        Assert.Equal("Tiểu Hắc", Chosen(viewModel.Skins));
        Assert.Equal("pack", _store.Current.SkinId);
    }

    [Fact]
    public void The_wardrobe_follows_the_cat_on_screen_when_its_pack_changes_or_goes_away()
    {
        _store.Update(settings => settings with { SkinId = "pack" });
        _skins.Add(new PetSkin { Id = "pack", Name = "Gói mới" });
        using SettingsViewModel viewModel = OpenViewModel();
        int catChanges = 0;
        viewModel.Wardrobe.OfferChanged += () => catChanges++;

        _skins[2] = new PetSkin { Id = "pack", Name = "Tên khác" };
        viewModel.RefreshSkins();
        Assert.Equal(1, catChanges);

        _skins.RemoveAt(2);
        viewModel.RefreshSkins();
        Assert.Equal(2, catChanges);
    }

    [Fact]
    public void A_pack_file_edit_that_leaves_the_list_alone_does_not_rebuild_it()
    {
        using SettingsViewModel viewModel = OpenViewModel();
        IReadOnlyList<SettingChoice> listed = viewModel.Skins;
        var announced = new List<string?>();
        viewModel.PropertyChanged += (_, e) => announced.Add(e.PropertyName);

        viewModel.RefreshSkins();

        Assert.Same(listed, viewModel.Skins);
        Assert.Empty(announced);
    }

    [Fact]
    public void A_closed_window_stops_listening_to_the_store()
    {
        SettingsViewModel viewModel = OpenViewModel();
        var announced = 0;
        viewModel.PropertyChanged += (_, _) => announced++;

        viewModel.Dispose();
        _store.Update(settings => settings with { MiniCount = 8 });

        Assert.Equal(0, announced);
    }

    [Theory]
    [InlineData("{ \"schemaVersion\": 99 }", "phiên bản mới hơn")]
    [InlineData(null, "Không mở được tệp cài đặt")]
    public void Settings_that_cannot_be_saved_are_reported_in_the_window(string? content, string expected)
    {
        using var folder = new TemporaryDirectory();
        string path = folder.File("settings.json");
        File.WriteAllText(path, content ?? "{ \"schemaVersion\": 1 }");
        using var locked = content == null ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None) : null;
        using var store = new SettingsStore(folder.Path, new ManualDebounceScheduler());

        using var viewModel = new SettingsViewModel(
            store, () => _skins, () => _skins[0], _processStarter, () => { });

        Assert.Contains(expected, viewModel.SaveWarning);
    }

    [Fact]
    public void Settings_that_can_be_saved_show_no_warning()
    {
        using SettingsViewModel viewModel = OpenViewModel();

        Assert.Null(viewModel.SaveWarning);
    }

    [Fact]
    public void The_data_folder_is_shown_and_opened_with_the_shell()
    {
        using SettingsViewModel viewModel = OpenViewModel();

        viewModel.OpenDataFolder();

        Assert.Equal(_dataRoot.Path, viewModel.DataRoot);
        Assert.Equal(_dataRoot.Path, _processStarter.Started?.FileName);
        Assert.True(_processStarter.Started?.UseShellExecute);
        Assert.Null(viewModel.FolderError);
    }

    [Fact]
    public void A_folder_that_cannot_be_opened_is_reported_instead_of_crashing()
    {
        _processStarter.Failure = new InvalidOperationException("No shell.");
        using SettingsViewModel viewModel = OpenViewModel();
        var announced = new List<string?>();
        viewModel.PropertyChanged += (_, e) => announced.Add(e.PropertyName);

        viewModel.OpenDataFolder();

        Assert.Equal("Không mở được thư mục dữ liệu.", viewModel.FolderError);
        Assert.Equal(new[] { nameof(SettingsViewModel.FolderError) }, announced);
    }

    private static string Chosen(IEnumerable<SettingChoice> choices) => Assert.Single(choices, c => c.IsChosen).Label;

    [Fact]
    public void A_taken_lock_shortcut_reaches_an_open_window_and_leaves_it_alone_once_closed()
    {
        var shortcut = new DeskShortcut();
        var announced = new List<string?>();
        using (var model = new SettingsViewModel(
            _store, () => _skins, () => _skins[0], _processStarter, () => { }, deskShortcut: shortcut))
        {
            model.PropertyChanged += (_, e) => announced.Add(e.PropertyName);

            shortcut.Report(true);

            Assert.True(model.IsDeskShortcutTaken);
            Assert.Equal(new[] { nameof(SettingsViewModel.IsDeskShortcutTaken) }, announced);
        }

        shortcut.Report(false);

        Assert.Single(announced);
    }

    private SettingsStore OpenStore() => new(_dataRoot.Path, new ManualDebounceScheduler());

    private SettingsViewModel OpenViewModel() => new(
        _store,
        () => _skins,
        () => _skins.FirstOrDefault(skin => skin.Id == _store.Current.SkinId) ?? _skins[0],
        _processStarter,
        () => _alertsPlayed++);
}
