using System;
using System.Collections.Generic;
using System.Linq;
using XiaoheiDesktopPet.Input;
using XiaoheiDesktopPet.Runtime;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class PasswordFieldTests : IDisposable
{
    private const int Tab = 0x09;
    private const int Enter = 0x0D;
    private const int DownArrow = 0x28;

    private readonly FakeKeyboardInput _keyboard = new();
    private readonly FakeForegroundApp _foreground = new();
    private readonly FakeFocusSource _focus = new();
    private readonly FakeFrameClock _clock = new();
    private readonly FakeTimeProvider _time = new();
    private readonly FakeTrayIcon _tray = new();
    private readonly Queue<Action> _uiQueue = new();
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SoundRig _sound = new();

    public void Dispose() => _dataRoot.Dispose();

    [Fact]
    public void A_password_field_covers_the_eyes_and_typing_is_neither_shown_heard_nor_counted()
    {
        RuntimeCoordinator coordinator = Start();

        Focus(FakeFocusSource.PasswordBox);
        _sound.PlayOut();
        Type();

        Assert.Equal(InputLevel.Shield, coordinator.InputLevel);
        Assert.True(coordinator.World.IsEyeCovered);
        Assert.Equal(0, coordinator.Typing.Today);
        Assert.Empty(_sound.PlayOut());
        Assert.Equal(SettingLabels.ShieldByPassword, _tray.ShieldReason);
        Assert.Contains(coordinator.World.Particles, particle => particle.Text == SettingLabels.ShieldByPassword);
    }

    [Fact]
    public void A_new_field_is_anonymous_until_the_app_says_it_is_not_a_password()
    {
        RuntimeCoordinator coordinator = Start();
        _focus.AnswersAtOnce = false;

        Focus(FakeFocusSource.TextBox);
        Assert.Equal(InputLevel.Anonymous, coordinator.InputLevel);
        AnswerLast(false);

        Assert.Equal(InputLevel.Normal, coordinator.InputLevel);
    }

    [Fact]
    public void A_field_the_app_cannot_tell_about_stays_anonymous()
    {
        RuntimeCoordinator coordinator = Start();
        _focus.AnswersAtOnce = false;

        Focus(FakeFocusSource.TextBox);
        AnswerLast(null);
        _time.Advance(TimeSpan.FromMinutes(1));
        _clock.Tick(1);

        Assert.Equal(InputLevel.Anonymous, coordinator.InputLevel);
        Assert.False(coordinator.World.IsEyeCovered);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_answer_that_takes_longer_than_the_time_limit_is_ignored(bool isPassword)
    {
        RuntimeCoordinator coordinator = Start();
        _focus.AnswersAtOnce = false;

        Focus(FakeFocusSource.TextBox);
        _time.Advance(PasswordFieldWatch.CheckLimit + TimeSpan.FromMilliseconds(1));
        AnswerLast(isPassword);

        Assert.Equal(InputLevel.Anonymous, coordinator.InputLevel);
    }

    [Theory]
    [InlineData(FakeFocusSource.TextBox, FakeFocusSource.PasswordBox, InputLevel.Shield)]
    [InlineData(FakeFocusSource.PasswordBox, FakeFocusSource.TextBox, InputLevel.Normal)]
    public void A_late_answer_for_an_earlier_field_never_sets_the_level_of_the_focused_one(
        int earlier, int focused, InputLevel expected)
    {
        RuntimeCoordinator coordinator = Start();
        _focus.AnswersAtOnce = false;
        Focus(earlier);
        int earlierCheck = _focus.CheckCount - 1;
        Focus(focused);

        _focus.Answer(earlierCheck);
        RunUiQueue();
        Assert.Equal(InputLevel.Anonymous, coordinator.InputLevel);

        _focus.Answer(_focus.CheckCount - 1);
        RunUiQueue();
        _focus.Answer(earlierCheck);
        RunUiQueue();

        Assert.Equal(expected, coordinator.InputLevel);
    }

    [Fact]
    public void Showing_the_password_does_not_lower_the_shield()
    {
        RuntimeCoordinator coordinator = Start();
        Focus(FakeFocusSource.PasswordBox);
        _focus.AnswersAtOnce = false;

        Focus(FakeFocusSource.PasswordBox);
        AnswerLast(false);

        Assert.Equal(InputLevel.Shield, coordinator.InputLevel);
        Assert.True(coordinator.World.IsEyeCovered);
    }

    [Fact]
    public void Clicking_show_password_and_returning_keeps_the_same_field_shielded()
    {
        RuntimeCoordinator coordinator = Start();
        Focus(FakeFocusSource.PasswordBox);
        _focus.AnswersAtOnce = false;

        Focus(FakeFocusSource.TextBox);
        AnswerLast(false);
        Assert.Equal(InputLevel.Normal, coordinator.InputLevel);
        Assert.Null(_tray.ShieldReason);

        Focus(FakeFocusSource.PasswordBox);
        AnswerLast(false);

        Assert.Equal(InputLevel.Shield, coordinator.InputLevel);
    }

    [Fact]
    public void A_field_seen_as_a_password_is_shielded_even_when_the_app_stops_answering_about_it()
    {
        RuntimeCoordinator coordinator = Start();
        Focus(FakeFocusSource.PasswordBox);
        Focus(FakeFocusSource.TextBox);
        _focus.AnswersAtOnce = false;

        Focus(FakeFocusSource.PasswordBox);
        AnswerLast(null);

        Assert.Equal(InputLevel.Shield, coordinator.InputLevel);
    }

    [Fact]
    public void The_shield_stays_up_until_the_next_field_has_answered()
    {
        RuntimeCoordinator coordinator = Start();
        Focus(FakeFocusSource.PasswordBox);
        _focus.AnswersAtOnce = false;

        Focus(FakeFocusSource.TextBox);
        Assert.True(coordinator.World.IsEyeCovered);
        AnswerLast(false);

        Assert.False(coordinator.World.IsEyeCovered);
        Assert.Equal(InputLevel.Normal, coordinator.InputLevel);
    }

    [Fact]
    public void After_a_password_field_a_field_that_never_answers_ends_up_anonymous()
    {
        RuntimeCoordinator coordinator = Start();
        Focus(FakeFocusSource.PasswordBox);
        _focus.AnswersAtOnce = false;

        Focus(FakeFocusSource.TextBox);
        _time.Advance(PasswordFieldWatch.CheckLimit + TimeSpan.FromMilliseconds(1));
        _clock.Tick(1);
        RunUiQueue();

        Assert.Equal(InputLevel.Anonymous, coordinator.InputLevel);
        Assert.False(coordinator.World.IsEyeCovered);
    }

    [Fact]
    public void A_key_typed_after_focus_moved_but_before_the_event_is_not_taken_for_the_earlier_field()
    {
        RuntimeCoordinator coordinator = Start();

        _focus.MoveSilently(FakeFocusSource.PasswordBox);
        Type();

        Assert.Equal(0, coordinator.Typing.Today);
        Assert.True(coordinator.World.IsEyeCovered);
    }

    [Theory]
    [InlineData(Tab)]
    [InlineData(Enter)]
    public void After_a_key_that_can_move_focus_nothing_is_normal_until_the_field_is_checked_again(int key)
    {
        RuntimeCoordinator coordinator = Start();

        Type(key);
        _focus.MoveWithinControlSilently(FakeFocusSource.PasswordBox);
        Type();
        Assert.Equal(InputLevel.Anonymous, coordinator.InputLevel);

        Wait(PasswordFieldWatch.SettleDelay);

        Assert.Equal(InputLevel.Shield, coordinator.InputLevel);
    }

    [Fact]
    public void A_tab_that_does_not_move_focus_leaves_typing_normal_again_after_the_check()
    {
        RuntimeCoordinator coordinator = Start();

        Type(Tab);
        Assert.Equal(InputLevel.Anonymous, coordinator.InputLevel);
        Wait(PasswordFieldWatch.SettleDelay);

        Assert.Equal(InputLevel.Normal, coordinator.InputLevel);
    }

    [Theory]
    [InlineData(Tab)]
    [InlineData(Enter)]
    public void A_key_that_can_move_focus_does_not_lower_the_shield_by_itself(int key)
    {
        RuntimeCoordinator coordinator = Start();
        Focus(FakeFocusSource.PasswordBox);

        Type(key);
        Assert.True(coordinator.World.IsEyeCovered);
        Wait(PasswordFieldWatch.SettleDelay);

        Assert.True(coordinator.World.IsEyeCovered);
    }

    [Fact]
    public void Bringing_another_window_to_the_front_checks_its_field_anew()
    {
        RuntimeCoordinator coordinator = Start();
        nint other = _foreground.Open("notepad");
        _focus.AnswersAtOnce = false;

        _keyboard.Window = other;
        _foreground.BringToFront(other);
        RunUiQueue();

        Assert.Equal(InputLevel.Anonymous, coordinator.InputLevel);
        AnswerLast(false);
        Assert.Equal(InputLevel.Normal, coordinator.InputLevel);
    }

    [Theory]
    [InlineData("WINWORD", true)]
    [InlineData("Photoshop", true)]
    [InlineData("msedge", false)]
    public void Office_and_graphics_apps_are_asked_for_the_Win32_style_only(string app, bool styleOnly)
    {
        Start();

        _foreground.BringToFront(_foreground.Open(app));
        RunUiQueue();

        Assert.Equal(styleOnly, _focus.LastCheckWasStyleOnly);
    }

    [Fact]
    public void Editing_the_Office_and_graphics_list_checks_the_front_field_again()
    {
        RuntimeCoordinator coordinator = Start();

        coordinator.Settings.Update(s => s with { PasswordStyleOnlyApps = s.PasswordStyleOnlyApps.Add("notepad") });
        RunUiQueue();

        Assert.True(_focus.LastCheckWasStyleOnly);
    }

    [Fact]
    public void A_terminal_stays_anonymous_however_its_field_answers()
    {
        RuntimeCoordinator coordinator = Start();

        _keyboard.Window = _foreground.Open("WindowsTerminal");
        _foreground.BringToFront(_keyboard.Window);
        RunUiQueue();

        Assert.Equal(InputLevel.Anonymous, coordinator.InputLevel);
    }

    [Fact]
    public void The_manual_switch_and_a_protected_app_keep_their_own_reason_on_a_password_field()
    {
        RuntimeCoordinator coordinator = Start();
        Focus(FakeFocusSource.PasswordBox);

        coordinator.Settings.Update(s => s with { ManualShield = true });
        Assert.Equal(SettingLabels.ShieldByHand, _tray.ShieldReason);

        coordinator.Settings.Update(s => s with { ManualShield = false, ProtectedApps = s.ProtectedApps.Add("notepad") });
        Assert.Equal(SettingLabels.ShieldByApp, _tray.ShieldReason);
    }

    [Fact]
    public void With_keyboard_reaction_off_a_password_field_still_covers_the_eyes()
    {
        RuntimeCoordinator coordinator = Start();
        coordinator.Settings.Update(s => s with { KeyboardReaction = false });

        Focus(FakeFocusSource.PasswordBox);

        Assert.True(coordinator.World.IsEyeCovered);
        Assert.Equal(SettingLabels.ShieldByPassword, _tray.ShieldReason);
    }

    [Fact]
    public void Exit_stops_the_checks_and_an_answer_that_arrives_afterwards_changes_nothing()
    {
        RuntimeCoordinator coordinator = Start();
        _focus.AnswersAtOnce = false;
        Focus(FakeFocusSource.PasswordBox);
        int checks = _focus.CheckCount;

        coordinator.Exit();
        RunUiQueue();
        _focus.Answer(checks - 1);
        _focus.MoveTo(FakeFocusSource.TextBox);
        RunUiQueue();

        Assert.Equal(1, _focus.StartCount);
        Assert.Equal(1, _focus.StopCount);
        Assert.False(_focus.IsWatched);
        Assert.Equal(checks, _focus.CheckCount);
        Assert.False(coordinator.World.IsEyeCovered);
    }

    [Theory]
    [InlineData(Tab)]
    [InlineData(Enter)]
    public void A_password_field_that_cannot_be_read_again_after_a_key_keeps_the_shield(int key)
    {
        RuntimeCoordinator coordinator = Start();
        Focus(FakeFocusSource.PasswordBox);
        _focus.AnswersAtOnce = false;

        Type(key);
        Wait(PasswordFieldWatch.SettleDelay);
        Wait(PasswordFieldWatch.CheckLimit + TimeSpan.FromSeconds(1));
        _clock.Tick(1);
        RunUiQueue();
        Assert.True(coordinator.World.IsEyeCovered);
        _focus.FailLast();
        RunUiQueue();
        _clock.Tick(1);
        RunUiQueue();

        Assert.Equal(InputLevel.Shield, coordinator.InputLevel);
    }

    [Fact]
    public void A_held_key_that_moves_focus_from_field_to_field_counts_once()
    {
        RuntimeCoordinator coordinator = Start();

        _keyboard.Down(DownArrow);
        RunUiQueue();
        _focus.AnswersAtOnce = false;
        Focus(FakeFocusSource.OtherTextBox);
        AnswerLast(false);
        _keyboard.Down(DownArrow);
        RunUiQueue();

        Assert.Equal(1, coordinator.Typing.Today);
    }

    private RuntimeCoordinator Start()
    {
        var coordinator = new RuntimeCoordinator(
            _keyboard,
            _foreground,
            _focus,
            _clock,
            new FakePackWatcher(),
            new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler()),
            new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler()),
            _time,
            _sound.Sound,
            _uiQueue.Enqueue,
            () => { },
            createStage: null,
            _ => _tray,
            _ => new FakeSettingsWindow());
        coordinator.Start();
        RunUiQueue();
        // Past the world's own key throttle.
        _clock.Tick(0.03);
        _clock.Tick(0.03);
        return coordinator;
    }

    private void Focus(int field)
    {
        _focus.MoveTo(field);
        RunUiQueue();
    }

    private void Wait(TimeSpan duration)
    {
        _time.Advance(duration);
        _clock.Tick(0.03);
        RunUiQueue();
    }

    private void AnswerLast(bool? isPassword)
    {
        _focus.AnswerLast(isPassword);
        RunUiQueue();
    }

    private void Type(int key = FakeKeyboardInput.LetterA)
    {
        _keyboard.Press(key);
        RunUiQueue();
    }

    private void RunUiQueue()
    {
        while (_uiQueue.TryDequeue(out Action? action))
        {
            action();
        }
    }
}
