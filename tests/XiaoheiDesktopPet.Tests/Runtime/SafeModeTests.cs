using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XiaoheiDesktopPet.Input;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Runtime;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class SafeModeTests : IDisposable
{
    private const double FrameSeconds = 0.030;

    private readonly FakeKeyboardInput _keyboard = new();
    private readonly FakeForegroundApp _foreground = new();
    private readonly FakeFocusSource _focus = new();
    private readonly FakeFrameClock _clock = new();
    private readonly FakeDesktopStage _stage = new();
    private readonly FakeTrayIcon _tray = new();
    private readonly FakeTimeProvider _time = new();
    private readonly Queue<Action> _uiQueue = new();
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly ManualDebounceScheduler _settingsScheduler = new();
    private readonly SoundRig _sound = new();

    public void Dispose() => _dataRoot.Dispose();

    [Fact]
    public void Turning_it_on_removes_the_hook_stops_every_reading_and_hides_the_stage()
    {
        RuntimeCoordinator coordinator = Start();
        nint other = _foreground.Open("game");

        TurnOn(coordinator);

        Assert.False(_keyboard.IsHooked);
        Assert.False(_keyboard.IsSubscribed);
        Assert.False(_foreground.IsWatched);
        Assert.False(_focus.IsWatched);
        Assert.Equal(1, _foreground.StopCount);
        Assert.Equal(1, _focus.StopCount);
        Assert.False(_stage.IsVisible);
        Assert.Equal(InputLevel.Off, coordinator.InputLevel);
        Assert.True(_tray.IsSafeMode);

        var before = Readings();
        _foreground.BringToFront(other);
        _focus.MoveTo(FakeFocusSource.PasswordBox);
        RunUiQueue();
        TickFrames(100);
        Assert.Equal(before, Readings());
    }

    [Fact]
    public void Turning_it_on_makes_no_further_call_to_any_input_port()
    {
        var ports = new TripwirePorts();
        RuntimeCoordinator coordinator = Start(ports);
        TurnOn(coordinator);

        ports.IsArmed = true;
        UseEverything(coordinator);

        Assert.Equal(0, ports.Trips);
    }

    [Fact]
    public void Launched_with_the_mode_on_it_creates_no_window_and_makes_no_input_call()
    {
        SaveModeOn();
        var ports = new TripwirePorts { IsArmed = true };

        RuntimeCoordinator coordinator = Start(ports);
        UseEverything(coordinator);
        coordinator.Exit();
        RunUiQueue();

        Assert.Equal(0, ports.Trips);
        Assert.False(ports.IsVisible);
        Assert.True(coordinator.Settings.Current.AntiCheatSafeMode);
    }

    [Fact]
    public void A_launch_with_the_mode_on_says_why_no_pet_is_there()
    {
        SaveModeOn();

        Start();

        Assert.True(_tray.IsSafeMode);
        Assert.Equal(SettingLabels.SafeModeHidesPet, Assert.Single(_tray.Notices));
    }

    [Fact]
    public void Turning_it_off_after_such_a_launch_opens_the_stage_and_only_then_hooks_the_keyboard()
    {
        SaveModeOn();
        _stage.DeferReady = true;
        RuntimeCoordinator coordinator = Start();
        Assert.Equal(0, _stage.OpenCount);

        TurnOff(coordinator);

        Assert.Equal(1, _stage.OpenCount);
        Assert.True(_stage.IsVisible);
        Assert.Equal(0, _keyboard.StartCount);
        _stage.BecomeReady();
        Assert.True(_keyboard.IsHooked);
        Assert.True(_foreground.IsWatched);
        Assert.True(_focus.IsWatched);
        Assert.False(_tray.IsSafeMode);
        Type();
        Assert.Equal(1, coordinator.Typing.Today);
    }

    [Fact]
    public void Turned_on_again_before_that_stage_is_ready_it_never_hooks_the_keyboard()
    {
        SaveModeOn();
        _stage.DeferReady = true;
        RuntimeCoordinator coordinator = Start();
        TurnOff(coordinator);

        TurnOn(coordinator);
        _stage.BecomeReady();

        Assert.Equal(0, _keyboard.StartCount);
        Assert.Equal(0, _focus.StartCount);
        Assert.False(_stage.IsVisible);
    }

    [Fact]
    public void Turning_it_off_reads_input_again_and_brings_the_pet_back_however_often_it_was_switched()
    {
        RuntimeCoordinator coordinator = Start();

        for (int round = 0; round < 3; round++)
        {
            TurnOn(coordinator);
            TurnOff(coordinator);
        }

        Assert.True(_stage.IsVisible);
        Assert.True(_keyboard.IsHooked);
        Assert.Equal(1, _stage.OpenCount);
        Type();
        Assert.Equal(1, coordinator.Typing.Today);
        TurnOn(coordinator);
        Assert.False(_keyboard.IsSubscribed);
        Assert.False(_foreground.IsWatched);
        Assert.False(_focus.IsWatched);
    }

    [Fact]
    public void A_pet_hidden_by_hand_is_still_hidden_afterwards()
    {
        RuntimeCoordinator coordinator = Start();
        coordinator.ToggleStageVisibility();
        RunUiQueue();

        TurnOn(coordinator);
        TurnOff(coordinator);

        Assert.False(_stage.IsVisible);
        Assert.True(_keyboard.IsHooked);
    }

    [Fact]
    public void The_manual_shield_is_not_shown_while_on_and_comes_back_unchanged()
    {
        RuntimeCoordinator coordinator = Start();
        coordinator.Settings.Update(settings => settings with { ManualShield = true });

        TurnOn(coordinator);

        Assert.True(coordinator.Settings.Current.ManualShield);
        Assert.False(coordinator.World.IsEyeCovered);
        Assert.Null(_tray.ShieldReason);

        TurnOff(coordinator);

        Assert.True(coordinator.World.IsEyeCovered);
        Assert.Equal(SettingLabels.ShieldByHand, _tray.ShieldReason);
        Assert.Equal(InputLevel.Shield, coordinator.InputLevel);
    }

    [Fact]
    public void A_field_check_still_waiting_on_an_app_changes_nothing_when_it_answers()
    {
        _focus.AnswersAtOnce = false;
        RuntimeCoordinator coordinator = Start();
        int pending = _focus.CheckCount - 1;

        TurnOn(coordinator);
        _focus.Answer(pending, isPassword: true);
        RunUiQueue();

        Assert.Equal(InputLevel.Off, coordinator.InputLevel);
        Assert.Null(_tray.ShieldReason);
    }

    [Fact]
    public void Nothing_but_the_switch_brings_the_pet_back_or_turns_the_mode_off()
    {
        RuntimeCoordinator coordinator = Start();
        TurnOn(coordinator);
        _tray.Notices.Clear();

        UseEverything(coordinator);

        Assert.False(_stage.IsVisible);
        Assert.False(_keyboard.IsHooked);
        Assert.True(coordinator.Settings.Current.AntiCheatSafeMode);
        // The second launch and the tray's show command each say why nothing appears.
        Assert.Equal(new[] { SettingLabels.SafeModeHidesPet, SettingLabels.SafeModeHidesPet }, _tray.Notices);
    }

    [Fact]
    public void A_key_pressed_before_the_mode_but_handled_after_it_does_nothing()
    {
        RuntimeCoordinator coordinator = Start();
        TickFrames(2);
        _keyboard.Press();

        TurnOn(coordinator);
        var before = Readings();
        RunUiQueue();

        Assert.Equal(before, Readings());
        Assert.Equal(0, coordinator.Typing.Today);
        Assert.DoesNotContain(coordinator.World.Particles, particle => particle.Kind == ParticleKind.KeyPop);
    }

    [Fact]
    public void A_key_held_while_the_mode_goes_on_counts_again_afterwards()
    {
        RuntimeCoordinator coordinator = Start();
        _keyboard.Down();
        RunUiQueue();

        TurnOn(coordinator);
        TurnOff(coordinator);
        Type();

        Assert.Equal(2, coordinator.Typing.Today);
    }

    [Fact]
    public void A_drag_in_progress_ends_when_the_mode_turns_on()
    {
        RuntimeCoordinator coordinator = Start();
        coordinator.World.BeginPointerInteraction(coordinator.World.MainCat, default, shiftHeld: true);

        TurnOn(coordinator);

        Assert.Null(coordinator.World.ActivePet);
        Assert.False(coordinator.World.IsSlingshotAiming);
    }

    [Fact]
    public void Typing_counts_pause_and_stay_saved_across_midnight()
    {
        RuntimeCoordinator coordinator = Start();
        Type();
        TurnOn(coordinator);

        _keyboard.Press();
        _time.Advance(TimeSpan.FromDays(1));
        TickFrames(40);
        RunUiQueue();

        Assert.Equal(0, coordinator.Typing.Today);
        Assert.Equal(1, coordinator.Typing.Total);
        TurnOff(coordinator);
        Type();
        coordinator.Exit();
        RunUiQueue();
        using var progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
        Assert.Equal(2, new TypingProgress(progress, _time).Total);
    }

    [Fact]
    public void The_choice_reaches_the_disk_at_once()
    {
        RuntimeCoordinator coordinator = Start();

        TurnOn(coordinator);

        using var saved = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
        Assert.True(saved.Current.AntiCheatSafeMode);
    }

    [Fact]
    public void Turned_on_with_settings_that_cannot_be_saved_it_says_the_next_launch_forgets_it()
    {
        File.WriteAllText(Path.Combine(_dataRoot.Path, "settings.json"), "{\"schemaVersion\": 99}");
        RuntimeCoordinator coordinator = Start();
        _tray.Notices.Clear();

        TurnOn(coordinator);

        Assert.Equal(SettingLabels.SafeModeNotSaved, Assert.Single(_tray.Notices));
        Assert.False(_keyboard.IsHooked);
    }

    [Fact]
    public void Turned_on_with_a_write_protected_settings_file_it_says_the_next_launch_forgets_it()
    {
        string file = Path.Combine(_dataRoot.Path, "settings.json");
        File.WriteAllText(file, "{\"schemaVersion\": 1}");
        File.SetAttributes(file, FileAttributes.ReadOnly);
        try
        {
            RuntimeCoordinator coordinator = Start();

            TurnOn(coordinator);

            Assert.Equal(SettingLabels.SafeModeNotSaved, Assert.Single(_tray.Notices));
        }
        finally
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }
    }

    private RuntimeCoordinator Start(TripwirePorts? ports = null)
    {
        var coordinator = new RuntimeCoordinator(
            (IKeyboardInput?)ports ?? _keyboard,
            (IForegroundAppSource?)ports ?? _foreground,
            (IFocusSource?)ports ?? _focus,
            _clock,
            new FakePackWatcher(),
            new SettingsStore(_dataRoot.Path, _settingsScheduler),
            new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler()),
            _time,
            _sound.Sound,
            _uiQueue.Enqueue,
            () => { },
            _ => (IDesktopStage?)ports ?? _stage,
            _ => _tray,
            _ => new FakeSettingsWindow());
        coordinator.Start();
        return coordinator;
    }

    private void SaveModeOn()
    {
        using var settings = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
        settings.Update(current => current with { AntiCheatSafeMode = true });
    }

    // Everything besides the switch itself that could wake something up.
    private void UseEverything(RuntimeCoordinator coordinator)
    {
        coordinator.BringForward();
        coordinator.ToggleStageVisibility();
        coordinator.ResetInput();
        coordinator.OpenSettings();
        RunUiQueue();
        coordinator.Settings.Update(settings => settings with { KeyboardReaction = false });
        coordinator.Settings.Update(settings => settings with { KeyboardReaction = true, ManualShield = true });
        coordinator.Settings.Update(settings => settings with { GameGuard = false });
        coordinator.Settings.Update(settings => settings with { GameGuard = true, SpanAllScreens = false });
        coordinator.Settings.Update(
            settings => settings with { PasswordStyleOnlyApps = settings.PasswordStyleOnlyApps.Add("editor") });
        TickFrames(100);
        RunUiQueue();
    }

    private void TurnOn(RuntimeCoordinator coordinator) => Switch(coordinator, isOn: true);

    private void TurnOff(RuntimeCoordinator coordinator) => Switch(coordinator, isOn: false);

    private static void Switch(RuntimeCoordinator coordinator, bool isOn)
        => coordinator.Settings.Update(settings => settings with { AntiCheatSafeMode = isOn });

    private object Readings() => (
        _foreground.ReadCount,
        _focus.ControlReadCount,
        _focus.CheckCount,
        _stage.CursorReadCount,
        _stage.PolledCursors.Count,
        _stage.CoverReadCount,
        _stage.KeepOnTopCount);

    // Two frames apart, so the world's key throttle lets the next press through.
    private void Type()
    {
        TickFrames(2);
        _keyboard.Press();
        RunUiQueue();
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
}
