using System;
using System.Collections.Generic;
using System.Linq;
using XiaoheiDesktopPet.Input;
using XiaoheiDesktopPet.Runtime;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class InputLevelTests : IDisposable
{
    private readonly FakeKeyboardInput _keyboard = new();
    private readonly FakeForegroundApp _foreground = new();
    private readonly FakeFrameClock _clock = new();
    private readonly FakeTrayIcon _tray = new();
    private readonly Queue<Action> _uiQueue = new();
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SoundRig _sound = new();
    private readonly nint _editor = FakeForegroundApp.FirstWindow;
    private readonly nint _terminal;
    private readonly nint _passwords;

    public InputLevelTests()
    {
        _terminal = _foreground.Open("WindowsTerminal");
        _passwords = _foreground.Open("KeePassXC");
    }

    public void Dispose() => _dataRoot.Dispose();

    [Fact]
    public void Typing_in_a_terminal_counts_bounces_and_sounds_like_any_typing()
    {
        RuntimeCoordinator coordinator = Start();

        SwitchTo(_terminal);
        Type();

        Assert.Equal(InputLevel.Anonymous, coordinator.InputLevel);
        Assert.Equal(1, coordinator.Typing.Today);
        Assert.Single(KeyPops(coordinator));
        Assert.NotEmpty(_sound.PlayOut());
        Assert.False(coordinator.World.IsEyeCovered);
    }

    [Fact]
    public void A_protected_app_covers_the_eyes_and_typing_is_neither_shown_heard_nor_counted()
    {
        RuntimeCoordinator coordinator = Start();

        SwitchTo(_passwords);
        _sound.PlayOut();
        Type();

        Assert.Equal(InputLevel.Shield, coordinator.InputLevel);
        Assert.True(coordinator.World.IsEyeCovered);
        Assert.Equal(0, coordinator.Typing.Today);
        Assert.Empty(KeyPops(coordinator));
        Assert.Empty(_sound.PlayOut());
        Assert.Equal(SettingLabels.ShieldByApp, _tray.ShieldReason);
        Assert.Contains(coordinator.World.Particles, particle => particle.Text == SettingLabels.ShieldByApp);
    }

    [Fact]
    public void The_shield_leaves_alerts_and_the_users_own_clicks_audible()
    {
        RuntimeCoordinator coordinator = Start();
        SwitchTo(_passwords);

        coordinator.World.Sound.PlayAlert();
        Assert.NotEmpty(_sound.PlayOut());

        coordinator.World.PokePet(coordinator.World.MainCat);
        Assert.NotEmpty(_sound.PlayOut());
    }

    [Fact]
    public void Leaving_the_protected_app_uncovers_the_eyes_and_typing_counts_again()
    {
        RuntimeCoordinator coordinator = Start();
        SwitchTo(_passwords);

        SwitchTo(_editor);
        Type();

        Assert.False(coordinator.World.IsEyeCovered);
        Assert.Null(_tray.ShieldReason);
        Assert.Equal(1, coordinator.Typing.Today);
    }

    [Fact]
    public void The_manual_switch_covers_the_eyes_and_is_still_on_after_a_restart()
    {
        RuntimeCoordinator first = Start();
        SetManualShield(first, true);
        Type();

        Assert.True(first.World.IsEyeCovered);
        Assert.Equal(0, first.Typing.Today);
        Assert.Equal(SettingLabels.ShieldByHand, _tray.ShieldReason);
        first.Exit();
        RunUiQueue();

        var tray = new FakeTrayIcon();
        RuntimeCoordinator second = Start(tray);

        Assert.True(second.World.IsEyeCovered);
        Assert.Equal(SettingLabels.ShieldByHand, tray.ShieldReason);
    }

    [Fact]
    public void Turning_the_switch_off_keeps_the_eyes_covered_by_a_protected_app_and_says_why()
    {
        RuntimeCoordinator coordinator = Start();
        SwitchTo(_passwords);
        SetManualShield(coordinator, true);
        Assert.Equal(SettingLabels.ShieldByHand, _tray.ShieldReason);

        SetManualShield(coordinator, false);

        Assert.True(coordinator.World.IsEyeCovered);
        Assert.Equal(SettingLabels.ShieldByApp, _tray.ShieldReason);
    }

    [Fact]
    public void A_key_typed_just_after_switching_to_a_protected_app_is_dropped_before_the_switch_is_announced()
    {
        RuntimeCoordinator coordinator = Start();

        _keyboard.Window = _passwords;
        _foreground.SwitchSilently(_passwords);
        Type();

        Assert.Equal(0, coordinator.Typing.Today);
        Assert.Empty(KeyPops(coordinator));
        Assert.True(coordinator.World.IsEyeCovered);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void A_key_is_dropped_if_the_shield_was_up_when_pressed_or_is_up_when_delivered(
        bool shieldAtPress, bool shieldAtDelivery)
    {
        RuntimeCoordinator coordinator = Start();
        SwitchTo(shieldAtPress ? _passwords : _editor);

        _keyboard.Press();
        _foreground.BringToFront(shieldAtDelivery ? _passwords : _editor);
        RunUiQueue();

        Assert.Equal(0, coordinator.Typing.Today);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void The_manual_switch_counts_at_the_press_and_at_the_delivery(bool onAtPress, bool onAtDelivery)
    {
        RuntimeCoordinator coordinator = Start();
        SetManualShield(coordinator, onAtPress);

        _keyboard.Press();
        SetManualShield(coordinator, onAtDelivery);
        RunUiQueue();

        Assert.Equal(0, coordinator.Typing.Today);
    }

    [Theory]
    [InlineData(InputLevel.Normal, InputLevel.Anonymous)]
    [InlineData(InputLevel.Normal, InputLevel.Shield)]
    [InlineData(InputLevel.Normal, InputLevel.Off)]
    [InlineData(InputLevel.Anonymous, InputLevel.Normal)]
    [InlineData(InputLevel.Anonymous, InputLevel.Shield)]
    [InlineData(InputLevel.Anonymous, InputLevel.Off)]
    [InlineData(InputLevel.Shield, InputLevel.Normal)]
    [InlineData(InputLevel.Shield, InputLevel.Anonymous)]
    [InlineData(InputLevel.Shield, InputLevel.Off)]
    [InlineData(InputLevel.Off, InputLevel.Normal)]
    [InlineData(InputLevel.Off, InputLevel.Anonymous)]
    [InlineData(InputLevel.Off, InputLevel.Shield)]
    public void Every_level_change_applies_at_once_and_releases_a_held_key(InputLevel from, InputLevel to)
    {
        RuntimeCoordinator coordinator = Start();
        Reach(coordinator, from);
        _keyboard.Down();
        RunUiQueue();
        long counted = coordinator.Typing.Today;

        Reach(coordinator, to);

        Assert.Equal(to, coordinator.InputLevel);
        Assert.Equal(to == InputLevel.Shield, coordinator.World.IsEyeCovered);
        Assert.Equal(to != InputLevel.Off, _keyboard.IsHooked);
        // The release was never seen, and the next press of the same key still has to get through.
        _keyboard.Down();
        RunUiQueue();
        bool passes = to is InputLevel.Normal or InputLevel.Anonymous;
        Assert.Equal(counted + (passes ? 1 : 0), coordinator.Typing.Today);
    }

    [Fact]
    public void Locking_or_unlocking_Windows_releases_held_keys()
    {
        RuntimeCoordinator coordinator = Start();
        _keyboard.Down();
        RunUiQueue();

        coordinator.ResetInput();
        RunUiQueue();
        _keyboard.Down();
        RunUiQueue();

        Assert.Equal(2, coordinator.Typing.Today);
    }

    [Fact]
    public void A_held_key_counts_once()
    {
        RuntimeCoordinator coordinator = Start();

        _keyboard.Down();
        _keyboard.Down();
        _keyboard.Down();
        RunUiQueue();

        Assert.Equal(1, coordinator.Typing.Today);
    }

    [Fact]
    public void With_keyboard_reaction_off_the_hook_is_removed_and_keys_already_queued_are_dropped()
    {
        RuntimeCoordinator coordinator = Start();
        _keyboard.Press();

        coordinator.Settings.Update(s => s with { KeyboardReaction = false });
        RunUiQueue();

        Assert.False(_keyboard.IsHooked);
        Assert.Equal(0, coordinator.Typing.Today);
    }

    [Fact]
    public void With_keyboard_reaction_off_a_protected_app_and_the_switch_still_cover_the_eyes()
    {
        RuntimeCoordinator coordinator = Start();
        coordinator.Settings.Update(s => s with { KeyboardReaction = false });

        SwitchTo(_passwords);
        Assert.True(coordinator.World.IsEyeCovered);
        SwitchTo(_editor);
        Assert.False(coordinator.World.IsEyeCovered);
        SetManualShield(coordinator, true);
        Assert.True(coordinator.World.IsEyeCovered);
    }

    [Fact]
    public void A_new_app_list_takes_effect_on_the_app_in_front()
    {
        RuntimeCoordinator coordinator = Start();

        coordinator.Settings.Update(s => s with { ProtectedApps = s.ProtectedApps.Add("notepad.exe") });

        Assert.True(coordinator.World.IsEyeCovered);
    }

    [Fact]
    public void An_app_that_cannot_be_identified_gets_anonymous_typing()
    {
        RuntimeCoordinator coordinator = Start();

        SwitchTo(_foreground.Open(processName: null));

        Assert.Equal(InputLevel.Anonymous, coordinator.InputLevel);
    }

    [Fact]
    public void An_app_that_is_identified_late_is_picked_up_without_a_key_press()
    {
        RuntimeCoordinator coordinator = Start();

        _foreground.SwitchSilently(_passwords);
        _clock.Tick(1);

        Assert.True(coordinator.World.IsEyeCovered);
    }

    [Fact]
    public void Exit_stops_watching_and_a_late_key_or_switch_changes_nothing()
    {
        RuntimeCoordinator coordinator = Start();
        _keyboard.Press();

        coordinator.Exit();
        RunUiQueue();
        _foreground.BringToFront(_passwords);
        RunUiQueue();

        Assert.Equal(1, _foreground.StartCount);
        Assert.Equal(1, _foreground.DisposeCount);
        Assert.False(coordinator.World.IsEyeCovered);
    }

    private RuntimeCoordinator Start(FakeTrayIcon? tray = null)
    {
        var coordinator = new RuntimeCoordinator(
            _keyboard,
            _foreground,
            new FakeFocusSource(),
            _clock,
            new FakePackWatcher(),
            new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler()),
            new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler()),
            new FakeTimeProvider(),
            _sound.Sound,
            _uiQueue.Enqueue,
            () => { },
            createStage: null,
            _ => tray ?? _tray,
            _ => new FakeSettingsWindow());
        coordinator.Start();
        // Past the world's own key throttle.
        _clock.Tick(0.03);
        _clock.Tick(0.03);
        return coordinator;
    }

    private void SwitchTo(nint window)
    {
        _keyboard.Window = window;
        _foreground.BringToFront(window);
        RunUiQueue();
    }

    private void SetManualShield(RuntimeCoordinator coordinator, bool isOn)
    {
        coordinator.Settings.Update(s => s with { ManualShield = isOn });
    }

    private void Reach(RuntimeCoordinator coordinator, InputLevel level)
    {
        SetManualShield(coordinator, level == InputLevel.Shield);
        coordinator.Settings.Update(s => s with { KeyboardReaction = level != InputLevel.Off });
        SwitchTo(level == InputLevel.Anonymous ? _terminal : _editor);
    }

    private void Type()
    {
        _keyboard.Press();
        RunUiQueue();
    }

    private void RunUiQueue()
    {
        while (_uiQueue.TryDequeue(out Action? action))
        {
            action();
        }
    }

    private static IEnumerable<Particle> KeyPops(RuntimeCoordinator coordinator)
        => coordinator.World.Particles.Where(particle => particle.Kind == ParticleKind.KeyPop);
}
