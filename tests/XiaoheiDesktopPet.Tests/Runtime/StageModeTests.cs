using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Runtime;
using XiaoheiDesktopPet.Settings;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class StageModeTests : IDisposable
{
    private const double FrameSeconds = 0.030;
    private const double LookSeconds = 0.2;

    private readonly FakeKeyboardInput _keyboard = new();
    private readonly FakeForegroundApp _foreground = new();
    private readonly FakeFrameClock _clock = new();
    private readonly FakeDesktopStage _desktop = new();
    private readonly List<FakeDeskStage> _desks = new();
    private readonly FakeTrayIcon _tray = new();
    private readonly FakeTimeProvider _time = new();
    private readonly Queue<Action> _uiQueue = new();
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SoundRig _sound = new();
    private int _desktopCreatedCount;

    public void Dispose() => _dataRoot.Dispose();

    private FakeDeskStage Desk => _desks[^1];

    [Fact]
    public void A_new_user_starts_in_desktop_only_with_no_desk_stage()
    {
        RuntimeCoordinator coordinator = Start();
        TickFrames(10);

        Assert.Equal(StageMode.DesktopOnly, coordinator.StageMode);
        Assert.True(_desktop.IsVisible);
        Assert.Empty(_desks);
    }

    [Fact]
    public void Dual_stage_adds_the_desk_stage_and_desktop_only_closes_it()
    {
        RuntimeCoordinator coordinator = Start();

        Choose(coordinator, StageMode.DualStage);

        Assert.True(Desk.IsOpen);
        Assert.True(_desktop.IsVisible);

        Choose(coordinator, StageMode.DesktopOnly);

        Assert.False(Desk.IsOpen);
        Assert.Equal(1, Desk.CloseCount);
        Assert.True(_desktop.IsVisible);
        Assert.Single(_desks);
    }

    [Fact]
    public void Desk_only_hides_the_desktop_stage_and_dual_stage_keeps_the_same_desk_stage()
    {
        RuntimeCoordinator coordinator = Start();

        Choose(coordinator, StageMode.DeskOnly);

        Assert.True(Desk.IsOpen);
        Assert.False(_desktop.IsVisible);

        Choose(coordinator, StageMode.DualStage);

        Assert.True(_desktop.IsVisible);
        Assert.Single(_desks);
        Assert.Equal(0, Desk.CloseCount);
        Assert.Equal(1, _desktopCreatedCount);
    }

    [Fact]
    public void The_saved_mode_is_restored_with_the_2d_pet_first()
    {
        SaveMode(StageMode.DualStage);
        _desktop.DeferReady = true;

        Start();

        Assert.True(_desktop.IsVisible);
        Assert.Empty(_desks);

        _desktop.BecomeReady();

        Assert.True(Desk.IsOpen);
    }

    [Fact]
    public void A_launch_in_desk_only_creates_no_desktop_stage_and_still_counts_typing()
    {
        SaveMode(StageMode.DeskOnly);

        RuntimeCoordinator coordinator = Start();
        TickFrames(2);
        Type();

        Assert.Equal(0, _desktopCreatedCount);
        Assert.True(Desk.IsOpen);
        Assert.True(_keyboard.IsHooked);
        Assert.Equal(1, coordinator.Typing.Today);
        Assert.NotEmpty(_sound.PlayOut());

        Choose(coordinator, StageMode.DualStage);

        Assert.Equal(1, _desktopCreatedCount);
        Assert.True(_desktop.IsVisible);
        Assert.Single(_desks);
    }

    [Fact]
    public void The_open_desk_stage_wears_the_skin_of_the_2d_pet_and_changes_with_it()
    {
        RuntimeCoordinator coordinator = Start();
        Choose(coordinator, StageMode.DualStage);

        Desk.Receive("""{"version":1,"type":"desk_ready","payload":{}}""");
        coordinator.Settings.Update(settings => settings with { SkinId = "sakura" });

        List<string> skins = Desk.Posted.Where(message => message.Contains("settings_sync")).ToList();
        Assert.Equal(2, skins.Count);
        Assert.Contains("xiaohei", skins[0]);
        Assert.Contains("sakura", skins[1]);
        Assert.Single(_desks);
        Assert.Equal(0, Desk.CloseCount);

        Choose(coordinator, StageMode.DesktopOnly);
        int posted = Desk.Posted.Count;
        coordinator.Settings.Update(settings => settings with { SkinId = "calico" });

        Assert.Equal(posted, Desk.Posted.Count);
    }

    [Fact]
    public void In_desk_only_nothing_brings_the_desktop_stage_up()
    {
        RuntimeCoordinator coordinator = Start();
        Choose(coordinator, StageMode.DeskOnly);

        coordinator.BringForward();
        coordinator.ToggleStageVisibility();
        RunUiQueue();

        Assert.False(_desktop.IsVisible);
    }

    [Fact]
    public void A_pet_hidden_by_hand_is_shown_again_by_choosing_a_mode_that_has_it()
    {
        RuntimeCoordinator coordinator = Start();
        coordinator.ToggleStageVisibility();
        RunUiQueue();

        Choose(coordinator, StageMode.DualStage);

        Assert.True(_desktop.IsVisible);
    }

    [Fact]
    public void Quitting_closes_the_desk_stage()
    {
        SaveMode(StageMode.DualStage);
        RuntimeCoordinator coordinator = Start();

        coordinator.Exit();
        RunUiQueue();

        Assert.Equal(1, Desk.CloseCount);
        Assert.False(Desk.IsOpen);
    }

    [Theory]
    [InlineData(StageMode.DeskOnly)]
    [InlineData(StageMode.DualStage)]
    public void A_missing_runtime_keeps_desktop_only_and_links_to_the_download(StageMode chosen)
    {
        RuntimeCoordinator coordinator = Start();
        Choose(coordinator, chosen);

        Desk.Fail(DeskStageFailure.RuntimeMissing);
        RunUiQueue();

        Assert.Equal(StageMode.DesktopOnly, coordinator.StageMode);
        Assert.True(_desktop.IsVisible);
        Assert.False(Desk.IsOpen);
        Assert.Single(_desks);
        Assert.Equal(SettingLabels.DeskRuntimeMissing, Assert.Single(_tray.Notices));
        Assert.Equal(SettingLabels.DeskRuntimeLink, _tray.NoticeLink);
        Assert.Contains(SettingLabels.DeskRuntimeLink, SettingLabels.DeskRuntimeMissing);
    }

    [Fact]
    public void Missing_page_files_are_reported_while_the_2d_pet_keeps_running()
    {
        SaveMode(StageMode.DeskOnly);
        RuntimeCoordinator coordinator = Start();

        Desk.Fail(DeskStageFailure.PageMissing);
        RunUiQueue();

        Assert.Equal(StageMode.DesktopOnly, coordinator.StageMode);
        Assert.True(_desktop.IsVisible);
        Assert.Equal(SettingLabels.DeskPageMissing, Assert.Single(_tray.Notices));
        Assert.Null(_tray.NoticeLink);
    }

    [Fact]
    public void A_crashed_stage_is_recreated_once_and_a_second_crash_within_a_minute_gives_up()
    {
        RuntimeCoordinator coordinator = Start();
        Choose(coordinator, StageMode.DeskOnly);

        Crash();

        Assert.Equal(2, _desks.Count);
        Assert.Equal(1, _desks[0].CloseCount);
        Assert.True(Desk.IsOpen);
        Assert.Empty(_tray.Notices);

        _time.Advance(TimeSpan.FromSeconds(59));
        Crash();

        Assert.Equal(2, _desks.Count);
        Assert.False(Desk.IsOpen);
        Assert.Equal(StageMode.DesktopOnly, coordinator.StageMode);
        Assert.True(_desktop.IsVisible);
        Assert.Equal(SettingLabels.DeskKeepsCrashing, Assert.Single(_tray.Notices));
    }

    [Fact]
    public void A_page_that_loads_but_never_gets_ready_counts_as_a_crash()
    {
        RuntimeCoordinator coordinator = Start();
        Choose(coordinator, StageMode.DualStage);

        for (int attempt = 0; attempt < 2; attempt++)
        {
            Desk.LoadPage();
            _time.Advance(TimeSpan.FromSeconds(11));
            TickFrames(1);
            RunUiQueue();
        }

        Assert.Equal(2, _desks.Count);
        Assert.Equal(StageMode.DesktopOnly, coordinator.StageMode);
        Assert.Single(_tray.Notices);
    }

    [Fact]
    public void Crashes_more_than_a_minute_apart_are_each_recovered()
    {
        RuntimeCoordinator coordinator = Start();
        Choose(coordinator, StageMode.DualStage);

        Crash();
        _time.Advance(TimeSpan.FromSeconds(61));
        Crash();

        Assert.Equal(3, _desks.Count);
        Assert.True(Desk.IsOpen);
        Assert.Equal(StageMode.DualStage, coordinator.StageMode);
    }

    [Fact]
    public void Choosing_the_desk_stage_again_after_giving_up_allows_one_recreation_again()
    {
        RuntimeCoordinator coordinator = Start();
        Choose(coordinator, StageMode.DualStage);
        Crash();
        Crash();

        Choose(coordinator, StageMode.DualStage);
        Crash();

        Assert.True(Desk.IsOpen);
        Assert.Equal(StageMode.DualStage, coordinator.StageMode);
    }

    [Fact]
    public void A_stage_that_was_closed_can_no_longer_change_anything()
    {
        RuntimeCoordinator coordinator = Start();
        Choose(coordinator, StageMode.DualStage);
        Choose(coordinator, StageMode.DesktopOnly);
        Choose(coordinator, StageMode.DualStage);

        _desks[0].Fail(DeskStageFailure.RuntimeMissing);
        _desks[0].FinishOpening();
        RunUiQueue();

        Assert.Equal(StageMode.DualStage, coordinator.StageMode);
        Assert.True(Desk.IsOpen);
        Assert.Empty(_tray.Notices);
    }

    [Theory]
    [InlineData(StageMode.DeskOnly, false)]
    [InlineData(StageMode.DualStage, true)]
    public void Safe_mode_closes_the_desk_stage_and_turning_it_off_restores_the_mode(StageMode mode, bool hasDesktop)
    {
        RuntimeCoordinator coordinator = Start();
        Choose(coordinator, mode);

        SetSafeMode(coordinator, true);

        Assert.False(Desk.IsOpen);
        Assert.False(_desktop.IsVisible);
        Assert.Equal(mode, coordinator.StageMode);

        SetSafeMode(coordinator, false);

        Assert.True(Desk.IsOpen);
        Assert.Equal(2, _desks.Count);
        Assert.Equal(hasDesktop, _desktop.IsVisible);
    }

    [Fact]
    public void A_launch_in_safe_mode_opens_neither_stage_until_it_is_turned_off()
    {
        SaveSettings(settings => settings with { StageMode = StageMode.DualStage, AntiCheatSafeMode = true });
        _desktop.DeferReady = true;
        RuntimeCoordinator coordinator = Start();

        Assert.Equal(0, _desktopCreatedCount);
        Assert.Empty(_desks);

        SetSafeMode(coordinator, false);

        Assert.True(_desktop.IsVisible);
        Assert.Empty(_desks);
        _desktop.BecomeReady();
        Assert.True(Desk.IsOpen);
    }

    [Fact]
    public void A_mode_chosen_during_safe_mode_applies_when_it_is_turned_off()
    {
        RuntimeCoordinator coordinator = Start();
        SetSafeMode(coordinator, true);

        Choose(coordinator, StageMode.DualStage);

        Assert.Empty(_desks);
        Assert.False(_desktop.IsVisible);

        SetSafeMode(coordinator, false);

        Assert.True(Desk.IsOpen);
        Assert.True(_desktop.IsVisible);
    }

    [Theory]
    [InlineData(StageMode.DeskOnly)]
    [InlineData(StageMode.DualStage)]
    public void The_desk_stage_is_kept_on_top_but_never_over_a_fullscreen_app(StageMode mode)
    {
        RuntimeCoordinator coordinator = Start();
        Choose(coordinator, mode);
        int before = Desk.KeepOnTopCount;

        Desk.FinishOpening();

        Assert.True(Desk.KeepOnTopCount > before);

        nint game = _foreground.Open("game");
        _foreground.Resize(game, Screens.Fullscreen(Screens.Primary));
        _foreground.BringToFront(game);
        RunUiQueue();
        _clock.Tick(LookSeconds);
        int raised = Desk.KeepOnTopCount;
        for (int look = 0; look < 5; look++)
        {
            _clock.Tick(LookSeconds);
        }

        Assert.Equal(raised, Desk.KeepOnTopCount);
    }

    [Fact]
    public void The_chosen_mode_is_saved_and_an_unknown_one_falls_back_to_desktop_only()
    {
        SaveMode(StageMode.DualStage);
        Assert.Equal(StageMode.DualStage, OpenStore().Current.StageMode);

        System.IO.File.WriteAllText(_dataRoot.File("settings.json"), "{\"schemaVersion\": 1, \"stageMode\": \"Hologram\"}");

        Assert.Equal(StageMode.DesktopOnly, OpenStore().Current.StageMode);
    }

    [Fact]
    public void The_cursor_is_polled_only_while_the_desk_stage_is_open()
    {
        RuntimeCoordinator coordinator = Start();
        Choose(coordinator, StageMode.DeskOnly);
        Desk.Pointer = new PointF(0.5f, 0.5f);

        Poll();

        Assert.Contains("hit_test", Desk.Posted[^1]);
        FakeDeskStage closed = Desk;
        SetSafeMode(coordinator, true);
        int asked = closed.Posted.Count;

        Poll();

        Assert.Equal(asked, closed.Posted.Count);
        coordinator.Stop();
    }

    [Fact]
    public void Settings_hears_of_a_taken_shortcut_only_while_the_stage_is_open()
    {
        RuntimeCoordinator coordinator = Start();
        Choose(coordinator, StageMode.DualStage);
        Desk.IsLockShortcutTaken = true;

        Desk.FinishOpening();

        Assert.True(coordinator.DeskShortcut.IsTaken);
        Choose(coordinator, StageMode.DesktopOnly);
        Assert.False(coordinator.DeskShortcut.IsTaken);
        coordinator.Stop();
    }

    private void Poll()
    {
        _time.Advance(TimeSpan.FromMilliseconds(30));
        TickFrames(1);
    }

    [Fact]
    public void An_activity_chosen_with_the_stage_off_opens_once_the_page_is_ready()
    {
        RuntimeCoordinator coordinator = Start();

        coordinator.Arbiter.Choose(ActivityArbiter.Fishing);
        RunUiQueue();
        Assert.Equal(StageMode.DualStage, coordinator.StageMode);
        Desk.FinishOpening();

        Assert.Contains(Desk.Posted, json => json.Contains("open_activity"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_crash_or_the_stage_going_off_ends_the_activity(bool isCrash)
    {
        RuntimeCoordinator coordinator = Start();
        Choose(coordinator, StageMode.DualStage);
        Desk.FinishOpening();
        coordinator.Arbiter.Choose(ActivityArbiter.Fishing);

        if (isCrash)
        {
            Crash();
        }
        else
        {
            Choose(coordinator, StageMode.DesktopOnly);
        }

        Assert.Null(coordinator.Arbiter.Chosen);
    }

    [Fact]
    public void A_fullscreen_app_pauses_the_page_without_closing_the_activity()
    {
        RuntimeCoordinator coordinator = Start();
        Choose(coordinator, StageMode.DeskOnly);
        Desk.FinishOpening();
        coordinator.Arbiter.Choose(ActivityArbiter.Fishing);
        var monitor = new System.Windows.Rect(0, 0, 1920, 1080);
        nint game = _foreground.Open("game");
        _foreground.Resize(game, new WindowShape(monitor, monitor, "Game", false, false, false, false));

        _foreground.BringToFront(game);
        TickFrames(10);

        Assert.Contains(Desk.Posted, json => json.Contains("game_guard_changed") && json.Contains("\"on\":true"));
        Assert.Equal(ActivityArbiter.Fishing, coordinator.Arbiter.Chosen);
    }

    private RuntimeCoordinator Start()
    {
        var coordinator = new RuntimeCoordinator(
            _keyboard,
            _foreground,
            new FakeFocusSource { AnswersAtOnce = false },
            _clock,
            new FakePackWatcher(),
            TestSkins.Create(),
            OpenStore(),
            new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler()),
            _time,
            _sound.Sound,
            _uiQueue.Enqueue,
            () => { },
            _ =>
            {
                _desktopCreatedCount++;
                return _desktop;
            },
            _ => _tray,
            _ => new FakeSettingsWindow(),
            () =>
            {
                _desks.Add(new FakeDeskStage());
                return Desk;
            });
        coordinator.Start();
        return coordinator;
    }

    private void Choose(RuntimeCoordinator coordinator, StageMode mode)
    {
        coordinator.Settings.Update(settings => settings with { StageMode = mode });
        RunUiQueue();
    }

    private void SetSafeMode(RuntimeCoordinator coordinator, bool isOn)
    {
        coordinator.Settings.Update(settings => settings with { AntiCheatSafeMode = isOn });
        RunUiQueue();
    }

    private void Crash()
    {
        Desk.Fail(DeskStageFailure.Crashed);
        RunUiQueue();
    }

    private void Type()
    {
        _keyboard.Press();
        RunUiQueue();
    }

    private SettingsStore OpenStore() => new(_dataRoot.Path, new ManualDebounceScheduler());

    private void SaveMode(StageMode mode) => SaveSettings(settings => settings with { StageMode = mode });

    private void SaveSettings(Func<PetSettings, PetSettings> change)
    {
        using SettingsStore store = OpenStore();
        store.Update(change);
    }

    private void TickFrames(int count)
    {
        foreach (int _ in Enumerable.Range(0, count))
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
}
