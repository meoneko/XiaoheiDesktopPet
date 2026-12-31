using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Runtime;
using XiaoheiDesktopPet.Settings;
using Xunit;
using Rectangle = System.Drawing.Rectangle;

namespace XiaoheiDesktopPet.Tests;

[Collection(CompanionSockets.Name)]
public sealed class CompanionStageTests : IDisposable
{
    private static readonly Rectangle DeskArea = new(1400, 600, 420, 440);

    private readonly FakeDesktopStage _desktop = new();
    private readonly FakeCompanionOverlay _overlay = new();
    private readonly FakeForegroundApp _foreground = new();
    private readonly FakeKeyboardInput _keyboard = new();
    private readonly FakeFrameClock _clock = new();
    private readonly ConcurrentQueue<Action> _uiQueue = new();
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SoundRig _sound = new();
    private readonly FakeTimeProvider _time = new();
    private FakeDeskStage? _desk;
    private RuntimeCoordinator? _coordinator;

    public void Dispose()
    {
        _coordinator?.Stop();
        _dataRoot.Dispose();
    }

    private RuntimeCoordinator Coordinator => _coordinator!;

    [Theory]
    [InlineData(StageMode.DesktopOnly, false)]
    [InlineData(StageMode.DeskOnly, true)]
    [InlineData(StageMode.DualStage, true)]
    public void The_badges_show_on_one_stage_only(StageMode mode, bool isOnDesk)
    {
        Start(mode);
        Report(CompanionState.Coding);

        _clock.Tick(0.1);

        AssertShownOn(isOnDesk, mode);
    }

    [Theory]
    [InlineData(StageMode.DesktopOnly, StageMode.DeskOnly)]
    [InlineData(StageMode.DesktopOnly, StageMode.DualStage)]
    [InlineData(StageMode.DeskOnly, StageMode.DesktopOnly)]
    [InlineData(StageMode.DeskOnly, StageMode.DualStage)]
    [InlineData(StageMode.DualStage, StageMode.DesktopOnly)]
    [InlineData(StageMode.DualStage, StageMode.DeskOnly)]
    public void A_change_of_mode_moves_them_without_losing_a_session_or_repeating_a_chime(
        StageMode from, StageMode to)
    {
        Start(from);
        Report(CompanionState.Done);
        _clock.Tick(0.1);
        Assert.NotEmpty(_sound.PlayOut());

        Coordinator.Settings.Update(s => s with { StageMode = to });
        RunUiQueue();
        OpenDesk();
        _clock.Tick(0.1);

        Assert.Single(Coordinator.Companion.Sessions.All);
        Assert.Empty(_sound.PlayOut());
        AssertShownOn(to != StageMode.DesktopOnly, to);
    }

    [Fact]
    public void They_stay_on_the_2D_pet_until_the_desk_window_shows_and_follow_that_window()
    {
        Start(StageMode.DualStage, opensDesk: false);
        Report(CompanionState.Coding);
        _clock.Tick(0.1);
        Assert.True(_desktop.ShowsCompanion);
        Assert.Null(_overlay.Area);

        OpenDesk();
        _clock.Tick(0.1);
        _desk!.Area = new Rectangle(10, 20, 210, 220);
        _clock.Tick(0.1);

        Assert.False(_desktop.ShowsCompanion);
        Assert.Equal(_desk.Area, _overlay.Area);
    }

    [Fact]
    public void The_cat_that_types_is_the_one_that_shows_the_sessions()
    {
        Start(StageMode.DualStage, opensDesk: false);
        Coordinator.World.MainCat.StateTimer = 600;
        Report(CompanionState.Coding);
        _clock.Tick(0.1);
        Assert.True(Coordinator.World.MainCat.TypingPoseSeconds > 0);
        Assert.Empty(Poses());

        OpenDesk();
        _clock.Tick(0.1);
        Assert.Equal(0, Coordinator.World.MainCat.TypingPoseSeconds);
        Report(CompanionState.Done);
        _clock.Tick(0.1);

        Assert.Equal(new[] { """{"typing":true}""", """{"typing":false}""" }, Poses());
    }

    [Fact]
    public void A_page_that_loads_again_is_told_the_pose()
    {
        Start(StageMode.DeskOnly);
        Report(CompanionState.Coding);
        _clock.Tick(0.1);
        _desk!.Posted.Clear();

        _desk.Receive("""{"version":1,"type":"desk_ready","payload":{}}""");

        Assert.Equal(new[] { """{"typing":true}""" }, Poses());
    }

    [Theory]
    [InlineData(StageMode.DeskOnly)]
    [InlineData(StageMode.DualStage)]
    public async Task A_mood_and_a_note_show_on_the_3D_cat(StageMode mode)
    {
        Start(mode, hasServer: true);

        Assert.Equal(CompanionCueOutcome.Shown, await Show(new CompanionCue(CompanionMood.Celebrate, null)));
        var note = new CompanionNote("private", IsMilestone: false);
        Assert.Equal(CompanionCueOutcome.Shown, await Show(new CompanionCue(null, note)));
        _clock.Tick(0.1);
        _clock.Tick(0.1);

        Assert.Equal(new[] { """{"typing":false,"mood":"celebrate"}""" }, Poses());
        Assert.True(_overlay.IsShown);
        Assert.DoesNotContain(_desk!.Posted, json => json.Contains("private"));
    }

    [Fact]
    public async Task Behind_the_shield_the_3D_cat_neither_types_nor_takes_a_mood()
    {
        Start(StageMode.DeskOnly, hasServer: true);
        Report(CompanionState.Coding);
        _clock.Tick(0.1);

        _foreground.BringToFront(_foreground.Open("keepass"));
        RunUiQueue();
        _clock.Tick(0.1);

        Assert.True(Coordinator.World.IsEyeCovered);
        Assert.Equal(CompanionCueOutcome.Hidden, await Show(new CompanionCue(CompanionMood.Love, null)));
        Assert.Equal(new[] { """{"typing":true}""", """{"typing":false}""" }, Poses());
    }

    [Fact]
    public async Task While_an_activity_is_open_the_3D_cat_acts_out_no_session()
    {
        Start(StageMode.DeskOnly, hasServer: true);
        Coordinator.Arbiter.Choose(ActivityArbiter.Fishing);
        Report(CompanionState.Coding);
        _clock.Tick(0.1);
        await Show(new CompanionCue(CompanionMood.Love, null));
        _clock.Tick(0.1);
        Assert.Empty(Poses());
        Assert.True(_overlay.IsShown);

        Coordinator.Arbiter.Close();
        _clock.Tick(0.1);

        Assert.Equal(new[] { """{"typing":true}""" }, Poses());
    }

    [Theory]
    [InlineData(StageMode.DeskOnly)]
    [InlineData(StageMode.DualStage)]
    public async Task A_covering_app_hides_them(StageMode mode)
    {
        Start(mode, hasServer: true);
        Report(CompanionState.Coding);
        _clock.Tick(0.1);

        var monitor = new System.Windows.Rect(0, 0, 1920, 1080);
        nint game = _foreground.Open("game");
        var shape = new WindowShape(monitor, monitor, "Game", false, false, false, false);
        _foreground.Resize(game, shape);
        var desk = new System.Windows.Rect(DeskArea.X, DeskArea.Y, DeskArea.Width, DeskArea.Height);
        _foreground.Resize(FakeDeskStage.WindowHandle, shape with { Bounds = desk });
        _foreground.Above.Add(shape);
        _foreground.BringToFront(game);
        _clock.Tick(0.2);

        Assert.False(_overlay.IsShown);
        Assert.Equal("""{"typing":false}""", Poses()[^1]);
        Assert.Equal(CompanionCueOutcome.Hidden, await Show(new CompanionCue(CompanionMood.Love, null)));
    }

    [Theory]
    [InlineData(StageMode.DeskOnly)]
    [InlineData(StageMode.DualStage)]
    public void Safe_mode_hides_them(StageMode mode)
    {
        Start(mode);
        Report(CompanionState.Coding);
        _clock.Tick(0.1);

        Coordinator.Settings.Update(s => s with { AntiCheatSafeMode = true });
        _clock.Tick(0.1);

        Assert.False(_overlay.IsShown);
        Assert.Single(Coordinator.Companion.Sessions.All);
    }

    [Fact]
    public void The_window_above_the_3D_cat_is_ordered_by_game_guard_and_closed_on_exit()
    {
        Start(StageMode.DeskOnly);
        Report(CompanionState.Coding);
        _clock.Tick(0.1);

        _clock.Tick(1);
        Assert.True(_overlay.KeepOnTopCount > 0);
        Coordinator.Stop();

        Assert.True(_overlay.IsClosed);
    }

    private void AssertShownOn(bool isOnDesk, StageMode mode)
    {
        Assert.Equal(isOnDesk, _overlay.IsShown);
        if (mode != StageMode.DeskOnly)
        {
            Assert.Equal(!isOnDesk, _desktop.ShowsCompanion);
        }
    }

    private void Report(CompanionState state)
    {
        Coordinator.Companion.Sessions.Apply(new CompanionEvent("manual", "a", state, "demo"), _clock.ElapsedSeconds);
        Coordinator.Companion.Stack.Update(Coordinator.Companion.Sessions.All);
    }

    private async Task<CompanionCueOutcome> Show(CompanionCue cue)
    {
        Task<CompanionCueOutcome> answer = Coordinator.Companion.ShowAsync(cue);
        RunUiQueue();
        return await answer;
    }

    private string[] Poses() => _desk!.Posted
        .Select(json => JsonDocument.Parse(json).RootElement)
        .Where(message => message.GetProperty("type").GetString() == "companion_pose")
        .Select(message => message.GetProperty("payload").GetRawText())
        .ToArray();

    private void Start(StageMode mode, bool opensDesk = true, bool hasServer = false)
    {
        var settings = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
        settings.Update(s => s with
        {
            StageMode = mode,
            CompanionServer = hasServer,
            CompanionPort = CompanionWire.FreePort()
        });
        _coordinator = new RuntimeCoordinator(
            _keyboard,
            _foreground,
            new FakeFocusSource(),
            _clock,
            new FakePackWatcher(),
            TestSkins.Create(),
            settings,
            new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler()),
            _time,
            _sound.Sound,
            _uiQueue.Enqueue,
            () => { },
            _ => _desktop,
            _ => new FakeTrayIcon(),
            _ => new FakeSettingsWindow(),
            () => _desk = new FakeDeskStage(),
            createOverlay: _ => _overlay);
        _coordinator.Start();
        RunUiQueue();
        if (opensDesk)
        {
            OpenDesk();
        }
    }

    [Fact]
    public void Until_the_page_of_the_desk_stage_is_ready_the_2D_pet_shows_the_sessions()
    {
        Start(StageMode.DualStage, opensDesk: false);
        _desk!.Area = DeskArea;

        _desk.LoadPage();
        _clock.Tick(0.03);

        Assert.True(_desktop.ShowsCompanion);
        _desk.FinishOpening();
        _clock.Tick(0.03);
        Assert.False(_desktop.ShowsCompanion);
    }

    private void OpenDesk()
    {
        if (_desk is { IsOpen: true, Area: null })
        {
            _desk.Area = DeskArea;
            _desk.FinishOpening();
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
