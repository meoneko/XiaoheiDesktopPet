using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Runtime;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

// What crosses the Host Bridge to the Desk Stage, seen from the messages it is posted.
public sealed class DeskInputTests : IDisposable
{
    private const int LetterB = 0x42;
    private const int Shift = 0xA0;
    private const double FrameSeconds = 0.030;
    private const double LookSeconds = 0.2;

    private readonly FakeKeyboardInput _keyboard = new();
    private readonly FakeMouseInput _mouse = new();
    private readonly FakeForegroundApp _foreground = new();
    private readonly FakeFocusSource _focus = new();
    private readonly FakeFrameClock _clock = new();
    private readonly FakeDesktopStage _desktop = new();
    private readonly FakeTimeProvider _time = new();
    private readonly Queue<Action> _uiQueue = new();
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SoundRig _sound = new();
    private readonly nint _terminal;
    private readonly nint _passwords;
    private FakeDeskStage _desk = null!;
    private RuntimeCoordinator? _coordinator;

    public DeskInputTests()
    {
        _terminal = _foreground.Open("WindowsTerminal");
        _passwords = _foreground.Open("KeePass");
    }

    public void Dispose()
    {
        _coordinator?.Stop();
        _dataRoot.Dispose();
    }

    [Fact]
    public void A_new_page_is_told_the_shield_and_game_guard_state()
    {
        Start();

        _desk.Receive("""{"version":1,"type":"desk_ready","payload":{}}""");

        Assert.Equal(
            new[] { "settings_sync", "privacy_changed", "game_guard_changed" }, Messages().Select(m => m.Type));
    }

    [Fact]
    public void At_normal_typing_key_codes_go_down_and_up_once_each()
    {
        Start();

        _keyboard.Down(Shift);
        _keyboard.Down(LetterB);
        _keyboard.Down(LetterB);
        _keyboard.Up(LetterB);
        _keyboard.Up(Shift);
        RunUiQueue();

        Assert.Equal(new[] { (Shift, true), (LetterB, true), (LetterB, false), (Shift, false) }, Keys());
    }

    [Fact]
    public void In_a_terminal_every_key_is_the_neutral_one()
    {
        Start();
        SwitchTo(_terminal);

        Press(LetterB);
        Press(Shift);

        Assert.Equal(new[] { (0, true), (0, false), (0, true), (0, false) }, Keys());
    }

    [Fact]
    public void A_field_not_yet_checked_gets_the_neutral_key()
    {
        Start();
        _focus.AnswersAtOnce = false;
        _focus.MoveTo(FakeFocusSource.OtherTextBox);
        RunUiQueue();

        Press(LetterB);

        Assert.Equal(new[] { (0, true), (0, false) }, Keys());
    }

    [Fact]
    public void A_key_held_into_a_stricter_level_is_reset_and_its_code_is_not_sent_again()
    {
        Start();
        _keyboard.Down(LetterB);
        RunUiQueue();

        SwitchTo(_terminal);
        _desk.Posted.Clear();
        _keyboard.Up(LetterB);
        RunUiQueue();

        Assert.Empty(Keys());
    }

    [Fact]
    public void Behind_the_shield_nothing_of_the_keyboard_or_mouse_crosses()
    {
        Start();
        _keyboard.Down(LetterB);
        RunUiQueue();
        _desk.Posted.Clear();

        SwitchTo(_passwords);

        Assert.Equal(new[] { "input_reset", "privacy_changed" }, Messages().Select(m => m.Type));
        Assert.True((bool)Messages()[^1].Payload["shielded"]!);
        _desk.Posted.Clear();
        _keyboard.Up(LetterB);
        Press(LetterB);
        _mouse.Click("left", isDown: true);
        _mouse.Wheel(120);
        _mouse.Pointer = new(0.1f, 0.2f);
        TickFrames(3);
        Assert.DoesNotContain(Messages(), m => m.Type == "input_event");

        SwitchTo(_foreground.Open("notepad"));

        Assert.False((bool)Messages().Last(m => m.Type == "privacy_changed").Payload["shielded"]!);
    }

    [Fact]
    public void Each_counted_key_is_told_without_its_code_by_the_rule_of_the_typing_count()
    {
        Start();

        _keyboard.Down(Shift);
        _keyboard.Down(LetterB);
        _keyboard.Down(LetterB);
        _keyboard.Up(LetterB);
        _keyboard.Up(Shift);
        SwitchTo(_terminal);
        Press(LetterB);
        SwitchTo(_passwords);
        Press(LetterB);

        Assert.Equal(new[] { "{}", "{}" }, Messages().Where(m => m.Type == "typed").Select(m => m.Payload.ToJsonString()));
    }

    [Fact]
    public void Safe_mode_resets_the_page_and_stops_reading_the_mouse()
    {
        Start();
        _keyboard.Down(LetterB);
        RunUiQueue();
        FakeDeskStage desk = _desk;

        Change(settings => settings with { AntiCheatSafeMode = true });

        Assert.Equal("input_reset", Read(desk.Posted[^1]).Type);
        Assert.False(desk.IsOpen);
        Assert.False(_mouse.IsRegistered);
    }

    [Fact]
    public void Removing_and_reinstalling_the_hook_resets_the_page_both_times()
    {
        Start();
        _keyboard.Down(LetterB);
        RunUiQueue();
        _desk.Posted.Clear();

        Change(settings => settings with { KeyboardReaction = false });
        Press(LetterB);
        _mouse.Click("left", isDown: true);
        TickFrames(2);

        Assert.Equal(new[] { "input_reset" }, Messages().Select(m => m.Type));

        _desk.Posted.Clear();
        Change(settings => settings with { KeyboardReaction = true });

        Assert.Equal("input_reset", Messages()[0].Type);
        Press(LetterB);
        Assert.Equal(new[] { (LetterB, true), (LetterB, false) }, Keys());
    }

    [Fact]
    public void A_session_lock_resets_the_page()
    {
        Start();
        _keyboard.Down(LetterB);
        RunUiQueue();
        _desk.Posted.Clear();

        _coordinator!.ResetInput();
        RunUiQueue();

        Assert.Equal("input_reset", Messages()[0].Type);
        _keyboard.Down(LetterB);
        RunUiQueue();
        Assert.Equal(new[] { (LetterB, true) }, Keys());
    }

    [Fact]
    public void Buttons_wheel_and_a_moved_pointer_reach_the_page()
    {
        Start();
        TickFrames(2);
        _desk.Posted.Clear();

        _mouse.Click("right", isDown: true);
        _mouse.Wheel(-120);
        _mouse.Pointer = new(0.25f, 0.75f);
        TickFrames(3);

        List<JsonNode> inputs = Messages().Where(m => m.Type == "input_event").Select(m => m.Payload).ToList();
        Assert.Equal(new[] { "button", "wheel", "pointer" }, inputs.Select(p => (string?)p["kind"]));
        Assert.Equal(("right", true), ((string?)inputs[0]["button"], (bool)inputs[0]["down"]!));
        Assert.Equal(-120, (int)inputs[1]["delta"]!);
        Assert.Equal((0.25, 0.75), ((double)inputs[2]["x"]!, (double)inputs[2]["y"]!));
    }

    [Fact]
    public void Desktop_only_counts_the_mouse_for_casts_and_types_on_the_2d_pet()
    {
        RuntimeCoordinator coordinator = Start(StageMode.DesktopOnly);

        // The world drops a press in its very first moments.
        TickFrames(3);
        Press(LetterB);
        TickFrames(3);

        Assert.True(_mouse.IsRegistered);
        Assert.Equal(0, _mouse.PointerReadCount);
        Assert.True(coordinator.World.MainCat.TypingBounceTimer > 0);
    }

    [Fact]
    public void In_dual_stage_the_2d_pet_does_not_type_and_the_key_is_heard_and_counted_once()
    {
        RuntimeCoordinator coordinator = Start();
        TickFrames(3);
        _sound.PlayOut();

        Press(LetterB);

        Assert.Equal(0, coordinator.World.MainCat.TypingBounceTimer);
        Assert.DoesNotContain(coordinator.World.Particles, p => p.Kind == ParticleKind.KeyPop);
        Assert.NotEmpty(_sound.PlayOut());
        Assert.Equal(1, coordinator.Typing.Today);
    }

    [Fact]
    public void Game_guard_and_a_window_over_the_desk_reach_the_page()
    {
        Start();
        var deskBounds = new System.Windows.Rect(100, 100, 400, 300);
        _foreground.Resize(FakeDeskStage.WindowHandle, new WindowShape(deskBounds, Screens.Primary, Screens.AppClass));
        nint game = _foreground.Open("game");
        _foreground.Resize(game, Screens.Fullscreen(Screens.Primary));
        _desk.Posted.Clear();

        SwitchTo(game);
        _clock.Tick(LookSeconds);

        Assert.Equal((true, false), LastGameGuard());

        _foreground.Above.Add(Screens.Fullscreen(Screens.Primary));
        _clock.Tick(LookSeconds);

        Assert.Equal((true, true), LastGameGuard());
    }

    // 499 keys and one button make the sixth cast, with no Desk Stage at all.
    [Fact]
    public void Keys_and_mouse_buttons_earn_casts_and_the_wheel_and_the_shield_do_not()
    {
        RuntimeCoordinator coordinator = Start(StageMode.DesktopOnly);
        foreach (int _ in Enumerable.Range(0, 498))
        {
            Press(LetterB);
        }

        SwitchTo(_terminal);
        Press(LetterB);
        _mouse.Wheel(120);
        _mouse.Click("left", isDown: false);
        SwitchTo(_passwords);
        Press(LetterB);
        _mouse.Click("left", isDown: true);
        RunUiQueue();
        Assert.Equal(5, coordinator.Typing.CastsEarned);

        SwitchTo(_terminal);
        _mouse.Click("right", isDown: true);
        RunUiQueue();

        Assert.Equal(6, coordinator.Typing.CastsEarned);
        Assert.Equal(499, coordinator.Typing.Total);
    }

    private (bool On, bool Covered) LastGameGuard()
    {
        JsonNode payload = Messages().Last(m => m.Type == "game_guard_changed").Payload;
        return ((bool)payload["on"]!, (bool)payload["covered"]!);
    }

    private static (string Type, JsonNode Payload) Read(string json)
    {
        JsonNode message = JsonNode.Parse(json)!;
        return ((string)message["type"]!, message["payload"]!);
    }

    private List<(string Type, JsonNode Payload)> Messages()
        => _desk.Posted.Select(Read).Where(m => m.Type != "hit_test").ToList();

    private IEnumerable<(int, bool)> Keys()
        => Messages()
            .Where(m => (m.Type == "input_event") && ((string?)m.Payload["kind"] == "key"))
            .Select(m => ((int)m.Payload["key"]!, (bool)m.Payload["down"]!));

    private RuntimeCoordinator Start(StageMode mode = StageMode.DualStage)
    {
        var store = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
        store.Update(settings => settings with { StageMode = mode });
        _coordinator = new RuntimeCoordinator(
            _keyboard,
            _foreground,
            _focus,
            _clock,
            new FakePackWatcher(),
            TestSkins.Create(),
            store,
            new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler()),
            _time,
            _sound.Sound,
            _uiQueue.Enqueue,
            () => { },
            _ => _desktop,
            _ => new FakeTrayIcon(),
            _ => new FakeSettingsWindow(),
            () => _desk = new FakeDeskStage(),
            _mouse);
        _coordinator.Start();
        RunUiQueue();
        return _coordinator;
    }

    private void Change(Func<PetSettings, PetSettings> change)
    {
        _coordinator!.Settings.Update(change);
        RunUiQueue();
    }

    private void SwitchTo(nint window)
    {
        _keyboard.Window = window;
        _foreground.BringToFront(window);
        RunUiQueue();
    }

    private void Press(int key)
    {
        _keyboard.Press(key);
        RunUiQueue();
    }

    private void TickFrames(int count)
    {
        foreach (int _ in Enumerable.Range(0, count))
        {
            _clock.Tick(FrameSeconds);
        }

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
