using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Runtime;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.Tray;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class RuntimeCoordinatorTests : IDisposable
{
    private const double FrameSeconds = 0.030;

    private readonly FakeKeyboardInput _keyboard = new();
    private readonly FakeFrameClock _clock = new();
    private readonly FakePackWatcher _packs = new();
    private readonly FakeDesktopStage _stage = new();
    private readonly FakeTrayIcon _tray = new();
    private readonly FakeSettingsWindow _settingsWindow = new();
    private readonly Queue<Action> _uiQueue = new();
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly ManualDebounceScheduler _progressScheduler = new();
    private readonly FakeTimeProvider _time = new();
    private readonly SoundRig _sound = new();
    private readonly FakeStudioStarter _studio = new();
    private int _shutdownCount;

    public void Dispose() => _dataRoot.Dispose();

    [Fact]
    public void Start_opens_the_desktop_only_stage_and_starts_input_and_pack_watching()
    {
        RuntimeCoordinator coordinator = StartCoordinator();

        Assert.Equal(StageMode.DesktopOnly, coordinator.StageMode);
        Assert.True(_stage.IsVisible);
        Assert.Equal(1, _keyboard.StartCount);
        Assert.Equal(1, _packs.StartCount);
    }

    [Fact]
    public void Input_and_frames_start_only_once_the_stage_is_ready()
    {
        _stage.DeferReady = true;
        StartCoordinator();
        TickFrames(1);

        Assert.Equal(0, _keyboard.StartCount);
        Assert.Equal(0, _packs.StartCount);
        Assert.Equal(0, _stage.RedrawCount);

        _stage.BecomeReady();
        TickFrames(1);

        Assert.Equal(1, _keyboard.StartCount);
        Assert.Equal(1, _packs.StartCount);
        Assert.Equal(1, _stage.RedrawCount);
    }

    [Fact]
    public void Exit_before_the_stage_is_ready_never_starts_input()
    {
        _stage.DeferReady = true;
        RuntimeCoordinator coordinator = StartCoordinator();

        coordinator.Exit();
        RunUiQueue();
        _stage.BecomeReady();

        Assert.Equal(0, _keyboard.StartCount);
        Assert.Equal(0, _packs.StartCount);
        AssertInputClockAndWatcherReleasedOnce();
    }

    [Fact]
    public void Key_press_reaches_the_world_after_hopping_to_the_ui_thread()
    {
        RuntimeCoordinator coordinator = StartCoordinator();
        TickFrames(2);

        _keyboard.Press();

        Assert.Empty(KeyPops(coordinator));
        RunUiQueue();
        Assert.Single(KeyPops(coordinator));
    }

    [Fact]
    public void Each_frame_feeds_the_cursor_to_the_world_and_redraws_the_stage()
    {
        RuntimeCoordinator coordinator = StartCoordinator();
        _stage.CursorPosition = new Point(123, 456);

        TickFrames(1);

        Assert.Equal(new Point(123, 456), coordinator.World.CursorPos);
        Assert.Equal(new Point(123, 456), Assert.Single(_stage.PolledCursors));
        Assert.Equal(1, _stage.RedrawCount);
    }

    [Fact]
    public void Stage_is_raised_at_most_once_every_150_ms()
    {
        StartCoordinator();
        int raisedAtStart = _stage.KeepOnTopCount;

        for (int frame = 0; frame < 4; frame++)
        {
            _clock.Tick(0.1);
        }

        Assert.Equal(2, _stage.KeepOnTopCount - raisedAtStart);
    }

    [Fact]
    public void Tray_toggle_hides_the_stage_stops_its_frames_and_brings_it_back()
    {
        RuntimeCoordinator coordinator = StartCoordinator();

        coordinator.ToggleStageVisibility();
        RunUiQueue();
        TickFrames(1);

        Assert.False(_stage.IsVisible);
        Assert.Equal(0, _stage.RedrawCount);

        coordinator.ToggleStageVisibility();
        RunUiQueue();
        TickFrames(1);

        Assert.True(_stage.IsVisible);
        Assert.Equal(1, _stage.RedrawCount);
    }

    [Fact]
    public void Runs_and_exits_without_a_desktop_stage()
    {
        RuntimeCoordinator coordinator = CreateCoordinator(createStage: null);
        coordinator.Start();
        TickFrames(2);

        _keyboard.Press();
        coordinator.ToggleStageVisibility();
        RunUiQueue();

        Assert.Single(KeyPops(coordinator));

        coordinator.Exit();
        RunUiQueue();

        AssertInputClockAndWatcherReleasedOnce();
        Assert.Equal(1, _tray.DisposeCount);
        Assert.Equal(1, _shutdownCount);
    }

    [Fact]
    public void Exit_closes_the_studio_opened_from_the_pet()
    {
        File.WriteAllBytes(_dataRoot.File("XiaoheiPetStudio.exe"), Array.Empty<byte>());
        RuntimeCoordinator coordinator = StartCoordinator();
        coordinator.LaunchPetStudio();
        Assert.True(_studio.IsOpen);

        coordinator.Exit();
        RunUiQueue();

        Assert.False(_studio.IsOpen);
        Assert.Equal(1, _shutdownCount);
    }

    [Fact]
    public void Exit_requested_twice_releases_every_port_once_and_shuts_down_once()
    {
        RuntimeCoordinator coordinator = StartCoordinator();

        coordinator.Exit();
        coordinator.Exit();
        RunUiQueue();
        coordinator.Stop();

        AssertInputClockAndWatcherReleasedOnce();
        Assert.Equal(1, _tray.DisposeCount);
        Assert.Equal(1, _stage.CloseCount);
        Assert.Equal(1, _shutdownCount);
        Assert.False(_packs.HasSubscribers);
        _keyboard.Press();
        Assert.Empty(_uiQueue);
    }

    [Theory]
    [InlineData("stage", 0, 0)]
    [InlineData("tray", 0, 1)]
    [InlineData("show", 1, 1)]
    [InlineData("keyboard", 1, 1)]
    [InlineData("watcher", 1, 1)]
    [InlineData("clock", 1, 1)]
    public void Failed_start_releases_whatever_it_created_exactly_once(string failingStep, int trayReleases, int stageCloses)
    {
        _stage.FailOnShow = failingStep == "show";
        _keyboard.FailOnStart = failingStep == "keyboard";
        _packs.FailOnStart = failingStep == "watcher";
        _clock.FailOnStart = failingStep == "clock";
        RuntimeCoordinator coordinator = CreateCoordinator(
            _ => failingStep == "stage" ? throw new InvalidOperationException() : _stage,
            _ => failingStep == "tray" ? throw new InvalidOperationException() : _tray);

        Assert.Throws<InvalidOperationException>(coordinator.Start);
        coordinator.Stop();

        AssertInputClockAndWatcherReleasedOnce();
        Assert.Equal(trayReleases, _tray.DisposeCount);
        Assert.Equal(stageCloses, _stage.CloseCount);
    }

    [Fact]
    public void Pack_changes_are_applied_on_the_ui_thread()
    {
        StartCoordinator();

        _packs.RaiseAvailablePacksChanged();
        _packs.RaiseActivePackReloaded();

        Assert.Equal(2, _uiQueue.Count);
        Assert.Equal(0, _stage.RedrawCount);
        RunUiQueue();
        Assert.Equal(1, _stage.RedrawCount);
    }

    [Fact]
    public void Saved_preferences_are_restored_to_the_pet_at_launch_without_effects()
    {
        SaveSettings(settings => settings with
        {
            SkinId = "calico",
            MiniCount = 10,
            SoundTheme = SoundTheme.CatChirp,
            KeyboardReaction = false
        });

        RuntimeCoordinator coordinator = StartCoordinator();

        Assert.Equal("calico", coordinator.World.CurrentSkin.Id);
        Assert.Equal(10, coordinator.World.MiniBlobCount);
        Assert.Equal(SoundTheme.CatChirp, coordinator.World.Sound.Theme);
        Assert.False(_keyboard.IsHooked);
        Assert.Empty(coordinator.World.Particles);
    }

    [Fact]
    public void A_changed_setting_reaches_the_pet_at_once()
    {
        RuntimeCoordinator coordinator = StartCoordinator();

        coordinator.Settings.Update(settings => settings with
        {
            SkinId = "mochi",
            MiniCount = 4,
            SoundTheme = SoundTheme.Marimba,
            KeyboardReaction = false
        });

        Assert.Equal("mochi", coordinator.World.CurrentSkin.Id);
        Assert.Equal(4, coordinator.World.MiniBlobCount);
        Assert.Equal(SoundTheme.Marimba, coordinator.World.Sound.Theme);
        Assert.False(_keyboard.IsHooked);
    }

    [Fact]
    public void A_remembered_skin_that_is_gone_shows_the_default_and_stays_saved()
    {
        SaveSettings(settings => settings with { SkinId = "removed-pack" });
        RuntimeCoordinator coordinator = StartCoordinator();
        _packs.RaiseAvailablePacksChanged();
        RunUiQueue();

        coordinator.Settings.Update(settings => settings with { MiniCount = 8 });
        coordinator.Exit();
        RunUiQueue();

        Assert.Equal(PetSettings.DefaultSkinId, coordinator.World.CurrentSkin.Id);
        Assert.Equal("removed-pack", OpenStore().Current.SkinId);
    }

    [Fact]
    public void Exit_flushes_changes_that_were_still_waiting_to_be_written()
    {
        RuntimeCoordinator coordinator = StartCoordinator();
        coordinator.Settings.Update(settings => settings with { SpanAllScreens = false });
        Assert.False(File.Exists(_dataRoot.File("settings.json")));

        coordinator.Exit();
        RunUiQueue();

        Assert.False(OpenStore().Current.SpanAllScreens);
    }

    [Theory]
    [InlineData("{ broken", "Đã khôi phục từ bản sao lưu")]
    [InlineData("{ \"schemaVersion\": 99 }", "phiên bản mới hơn")]
    public void A_settings_file_problem_shows_a_short_notice(string content, string expected)
    {
        File.WriteAllText(_dataRoot.File("settings.json.bak"), "{ \"schemaVersion\": 1 }");
        File.WriteAllText(_dataRoot.File("settings.json"), content);

        StartCoordinator();

        Assert.Contains(expected, Assert.Single(_tray.Notices));
    }

    [Fact]
    public void Losing_the_settings_without_a_backup_is_reported()
    {
        File.WriteAllText(_dataRoot.File("settings.json"), "{ broken");

        StartCoordinator();

        Assert.Contains("mặc định", Assert.Single(_tray.Notices));
    }

    [Fact]
    public void A_healthy_launch_shows_no_notice()
    {
        SaveSettings(settings => settings with { MiniCount = 5 });

        StartCoordinator();

        Assert.Empty(_tray.Notices);
    }

    [Fact]
    public void A_second_launch_brings_a_hidden_pet_back()
    {
        RuntimeCoordinator coordinator = StartCoordinator();
        coordinator.ToggleStageVisibility();
        RunUiQueue();

        coordinator.BringForward();

        Assert.False(_stage.IsVisible);
        RunUiQueue();
        Assert.True(_stage.IsVisible);
        Assert.Single(coordinator.World.Particles, particle => particle.Kind == ParticleKind.FloatingText);
    }

    [Fact]
    public void The_settings_window_opens_on_the_ui_thread_also_while_the_pet_is_hidden()
    {
        RuntimeCoordinator coordinator = StartCoordinator();
        coordinator.ToggleStageVisibility();
        RunUiQueue();

        coordinator.OpenSettings();

        Assert.Equal(0, _settingsWindow.OpenCount);
        RunUiQueue();
        Assert.Equal(1, _settingsWindow.OpenCount);
        Assert.False(_stage.IsVisible);
    }

    [Fact]
    public void Exit_closes_the_settings_window_and_it_cannot_be_opened_afterwards()
    {
        RuntimeCoordinator coordinator = StartCoordinator();

        coordinator.Exit();
        coordinator.OpenSettings();
        RunUiQueue();

        Assert.Equal(1, _settingsWindow.CloseCount);
        Assert.Equal(0, _settingsWindow.OpenCount);
    }

    [Fact]
    public void Skin_lists_hear_of_pack_changes_once_the_pet_has_picked_its_skin()
    {
        SaveSettings(settings => settings with { SkinId = "calico" });
        RuntimeCoordinator coordinator = StartCoordinator();
        coordinator.World.SelectSkin(0);
        string? shownWhenHeard = null;
        coordinator.SkinsChanged += () => shownWhenHeard = coordinator.World.CurrentSkin.Id;

        _packs.RaiseAvailablePacksChanged();
        RunUiQueue();

        Assert.Equal("calico", shownWhenHeard);
    }

    [Fact]
    public void Every_key_press_is_counted_even_those_the_pet_does_not_react_to()
    {
        RuntimeCoordinator coordinator = StartCoordinator();
        TickFrames(2);

        _keyboard.Press();
        _keyboard.Press();
        _keyboard.Press();

        Assert.Equal(0, coordinator.Typing.Today);
        RunUiQueue();
        Assert.Equal(3, coordinator.Typing.Today);
        Assert.Single(KeyPops(coordinator));
    }

    [Fact]
    public void Typing_is_counted_and_written_while_the_pet_is_hidden()
    {
        RuntimeCoordinator coordinator = StartCoordinator();
        coordinator.ToggleStageVisibility();
        _keyboard.Press();
        RunUiQueue();

        _time.Advance(TimeSpan.FromSeconds(30));
        _clock.Tick(30);
        _progressScheduler.Flush();

        Assert.Equal(1, OpenTyping().Total);
    }

    [Fact]
    public void Exit_writes_counts_that_were_still_waiting()
    {
        RuntimeCoordinator coordinator = StartCoordinator();
        _keyboard.Press();
        RunUiQueue();
        TickFrames(1);
        Assert.False(File.Exists(_dataRoot.File("progress.json")));

        coordinator.Exit();
        RunUiQueue();

        Assert.Equal(1, OpenTyping().Total);
    }

    [Fact]
    public void Problems_in_both_files_are_reported_together_and_each_names_its_data()
    {
        File.WriteAllText(_dataRoot.File("settings.json"), "{ broken");
        File.WriteAllText(_dataRoot.File("progress.json"), "{ \"schemaVersion\": 99 }");

        StartCoordinator();

        string notice = Assert.Single(_tray.Notices);
        Assert.Contains("Tệp cài đặt bị lỗi", notice);
        Assert.Contains("Tệp tiến độ (số lần gõ phím) do phiên bản mới hơn", notice);
        // Windows cuts a longer balloon off.
        Assert.True(notice.Length <= 255, notice);
    }

    [Theory]
    [InlineData("{ broken", "Đã khôi phục từ bản sao lưu")]
    [InlineData("{ \"schemaVersion\": 99 }", "phiên bản mới hơn")]
    public void A_progress_file_problem_shows_a_short_notice(string content, string expected)
    {
        File.WriteAllText(_dataRoot.File("progress.json.bak"), "{ \"schemaVersion\": 1 }");
        File.WriteAllText(_dataRoot.File("progress.json"), content);

        StartCoordinator();

        string notice = Assert.Single(_tray.Notices);
        Assert.StartsWith("Tệp tiến độ (số lần gõ phím)", notice);
        Assert.Contains(expected, notice);
    }

    [Fact]
    public void Muting_typing_leaves_effects_and_alerts_audible()
    {
        RuntimeCoordinator coordinator = StartCoordinator();
        TickFrames(2);

        coordinator.Settings.Update(s => s with { TypingSound = s.TypingSound with { Muted = true } });
        _keyboard.Press();
        RunUiQueue();
        Assert.Empty(_sound.PlayOut());

        coordinator.World.PokePet(coordinator.World.MainCat);
        Assert.NotEmpty(_sound.PlayOut());
        coordinator.World.Sound.PlayAlert();
        Assert.NotEmpty(_sound.PlayOut());
    }

    [Fact]
    public void A_saved_mute_applies_from_the_first_key_press()
    {
        SaveSettings(settings => settings.WithTypingAndEffectsMuted(true));
        RuntimeCoordinator coordinator = StartCoordinator();
        TickFrames(2);

        _keyboard.Press();
        RunUiQueue();
        coordinator.World.PokePet(coordinator.World.MainCat);

        Assert.Empty(_sound.PlayOut());
        Assert.Equal(0, _sound.Output.OpenCount);
    }

    [Fact]
    public void Exit_closes_the_audio_device_and_later_sounds_are_ignored()
    {
        RuntimeCoordinator coordinator = StartCoordinator();
        coordinator.World.Sound.PlayAlert();
        _sound.Player.Pump();

        coordinator.Exit();
        RunUiQueue();
        coordinator.World.Sound.PlayAlert();

        Assert.False(_sound.Output.IsOpen);
        Assert.Empty(_sound.PlayOut());
        Assert.Equal(1, _sound.Output.OpenCount);
    }

    private SettingsStore OpenStore() => new(_dataRoot.Path, new ManualDebounceScheduler());

    private TypingProgress OpenTyping() => new(new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler()), _time);

    private void SaveSettings(Func<PetSettings, PetSettings> change)
    {
        using SettingsStore store = OpenStore();
        store.Update(change);
    }

    private RuntimeCoordinator StartCoordinator()
    {
        RuntimeCoordinator coordinator = CreateCoordinator(_ => _stage);
        coordinator.Start();
        return coordinator;
    }

    private RuntimeCoordinator CreateCoordinator(
        Func<RuntimeCoordinator, IDesktopStage>? createStage,
        Func<RuntimeCoordinator, ITrayIcon>? createTray = null)
    {
        SettingsStore settings = OpenStore();
        var coordinator = new RuntimeCoordinator(
            _keyboard,
            new FakeForegroundApp(),
            new FakeFocusSource { AnswersAtOnce = false },
            _clock,
            _packs,
            TestSkins.Create(),
            settings,
            new ProgressStore(_dataRoot.Path, _progressScheduler),
            _time,
            _sound.Sound,
            _uiQueue.Enqueue,
            () => _shutdownCount++,
            createStage,
            createTray ?? (_ => _tray),
            _ => _settingsWindow,
            studioLauncher: new PetStudioLauncher(_studio, _dataRoot.Path));
        return coordinator;
    }

    private void TickFrames(int count)
    {
        for (int frame = 0; frame < count; frame++)
        {
            _clock.Tick(FrameSeconds);
        }
    }

    private void RunUiQueue()
    {
        while (_uiQueue.TryDequeue(out Action? action))
        {
            action();
        }
    }

    private void AssertInputClockAndWatcherReleasedOnce()
    {
        Assert.Equal(1, _keyboard.DisposeCount);
        Assert.Equal(1, _clock.DisposeCount);
        Assert.Equal(1, _packs.StopCount);
    }

    private static IEnumerable<Particle> KeyPops(RuntimeCoordinator coordinator)
        => coordinator.World.Particles.Where(particle => particle.Kind == ParticleKind.KeyPop);
}
