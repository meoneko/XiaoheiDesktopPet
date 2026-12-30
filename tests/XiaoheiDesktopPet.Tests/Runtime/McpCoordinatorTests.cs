using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Runtime;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

[Collection(CompanionSockets.Name)]
public sealed class McpCoordinatorTests : IDisposable
{
    private readonly FakeDesktopStage _stage = new();
    private readonly FakeFrameClock _clock = new();
    private readonly FakeForegroundApp _foreground = new();
    private readonly FakeKeyboardInput _keyboard = new();
    private readonly ConcurrentQueue<Action> _uiQueue = new();
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SoundRig _sound = new();
    private readonly int _port = CompanionWire.FreePort();
    private RuntimeCoordinator? _coordinator;

    public void Dispose()
    {
        _coordinator?.Stop();
        _dataRoot.Dispose();
    }

    private RuntimeCoordinator Coordinator => _coordinator!;

    private CompanionCues Cues => Coordinator.Companion.Cues;

    [Fact]
    public void A_call_over_the_wire_reaches_the_pet_and_plays_no_sound_and_changes_no_setting()
    {
        Start();
        PetSettings before = Coordinator.Settings.Current;
        _sound.PlayOut();

        McpAnswer note = Post(McpWire.Call("show_note", ("text", "Xin chào")));
        McpAnswer mood = Post(McpWire.Call("set_mood", ("mood", "celebrate")));
        _clock.Tick(0.02);

        Assert.False(note.IsToolError);
        Assert.False(mood.IsToolError);
        Assert.Equal("Xin chào", Cues.Note?.Text);
        Assert.True(Coordinator.World.MainCat.HappyTimer > 0);
        Assert.Empty(_sound.PlayOut());
        Assert.Equal(before, Coordinator.Settings.Current);
    }

    [Fact]
    public void Hidden_by_the_user_the_answer_is_hidden_and_nothing_comes_back()
    {
        Start();
        Coordinator.ToggleStageVisibility();
        RunUiQueue();

        Assert.Equal(CompanionCueOutcome.Hidden, ShowNote());
        Assert.Equal(CompanionCueOutcome.Hidden, ShowMood());
        Coordinator.ToggleStageVisibility();
        RunUiQueue();
        _clock.Tick(0.02);

        Assert.Null(Cues.Note);
        Assert.Equal(0, Coordinator.World.MainCat.HappyTimer);
    }

    [Fact]
    public void What_was_on_screen_before_hiding_does_not_come_back()
    {
        Start();
        ShowNote();
        ShowMood();
        _clock.Tick(0.02);
        Assert.NotEmpty(Coordinator.World.Particles);

        Coordinator.ToggleStageVisibility();
        RunUiQueue();
        _clock.Tick(0.02);
        Coordinator.ToggleStageVisibility();
        RunUiQueue();
        _clock.Tick(0.02);
        _clock.Tick(0.02);

        Assert.Null(Cues.Note);
        Assert.Empty(Coordinator.World.Particles);
    }

    // A hidden window keeps its last picture and shows it again before the next frame.
    [Fact]
    public void Hiding_redraws_the_stage_once_without_the_note()
    {
        Start();
        ShowNote();
        Coordinator.ToggleStageVisibility();
        RunUiQueue();
        int drawn = _stage.RedrawCount;

        _clock.Tick(0.02);
        _clock.Tick(0.02);

        Assert.Equal(drawn + 1, _stage.RedrawCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void In_safe_mode_the_answer_is_hidden(bool isLaunchedInIt)
    {
        Start(isSafeMode: isLaunchedInIt);
        if (!isLaunchedInIt)
        {
            ShowNote();
            Coordinator.Settings.Update(s => s with { AntiCheatSafeMode = true });
        }

        _clock.Tick(2);

        Assert.Null(Cues.Note);
        Assert.Equal(CompanionCueOutcome.Hidden, ShowNote());
        Assert.Null(Cues.Note);
    }

    [Fact]
    public void Under_a_fullscreen_app_the_answer_is_hidden_and_an_open_note_is_dropped()
    {
        Start();
        ShowNote();

        Cover(new[] { Screens.Primary }, Screens.Fullscreen(Screens.Primary));

        Assert.Null(Cues.Note);
        Assert.Equal(CompanionCueOutcome.Hidden, ShowNote());
    }

    [Theory]
    [InlineData(960, CompanionCueOutcome.Hidden)]
    [InlineData(-1000, CompanionCueOutcome.Shown)]
    public void With_a_second_screen_only_the_cat_on_the_covered_one_is_hidden(double catX, CompanionCueOutcome expected)
    {
        Start();
        Cover(new[] { Screens.Left, Screens.Primary }, Screens.Fullscreen(Screens.Primary));
        Coordinator.World.MainCat.X = catX;
        Coordinator.World.MainCat.Y = 900;

        Assert.Equal(expected, ShowNote());
    }

    [Fact]
    public void Under_the_privacy_shield_the_cat_keeps_covering_its_eyes()
    {
        Start();
        Coordinator.Settings.Update(s => s with { ManualShield = true });

        CompanionCueOutcome outcome = ShowMood();
        _clock.Tick(0.02);

        Assert.Equal(CompanionCueOutcome.Shown, outcome);
        Assert.True(Coordinator.World.IsEyeCovered);
        Assert.Equal(0, Coordinator.World.MainCat.HappyTimer);
    }

    [Fact]
    public void A_mood_leaves_the_cat_typing_along_without_a_jump()
    {
        Start();
        PetEntity cat = Coordinator.World.MainCat;
        cat.StateTimer = 1000;
        ReportAgentCoding();
        _clock.Tick(0.02);
        double typedBefore = cat.TypingPoseSeconds;
        Assert.True(typedBefore > 0);

        ShowMood(CompanionMood.Celebrate);
        for (int frame = 0; frame < 60; frame++)
        {
            _clock.Tick(0.02);
        }

        Assert.True(cat.TypingPoseSeconds > typedBefore);
        Assert.Equal(PetState.Idle, cat.State);
        Assert.Equal(0, cat.Vy);
    }

    private string Token => CompanionToken.TryRead(_dataRoot.Path)!;

    private void ReportAgentCoding()
    {
        Assert.Equal(204, CompanionWire.Send(_port, Token, CompanionWire.Event()));
        RunUiQueue();
    }

    private CompanionCueOutcome ShowNote()
        => Show(new CompanionCue(null, new CompanionNote("Ghi chú", IsMilestone: false)));

    private CompanionCueOutcome ShowMood(CompanionMood mood = CompanionMood.Happy) => Show(new CompanionCue(mood, null));

    private CompanionCueOutcome Show(CompanionCue cue)
    {
        Task<CompanionCueOutcome> outcome = Coordinator.Companion.ShowAsync(cue);
        RunUiQueue();
        return outcome.GetAwaiter().GetResult();
    }

    private McpAnswer Post(System.Text.Json.Nodes.JsonObject call)
    {
        byte[] body = Encoding.UTF8.GetBytes(McpWire.LegacyBody("tools/call", call));
        string head = CompanionWire.Head(
            _port, Token, body.Length, path: "/mcp", extra: $"MCP-Protocol-Version: {McpWire.Legacy}");
        Task<string> reply = Task.Factory.StartNew(
            () => CompanionWire.Exchange(_port, head, body), TaskCreationOptions.LongRunning);
        while (!reply.Wait(5))
        {
            RunUiQueue();
        }

        return McpWire.Parse(reply.GetAwaiter().GetResult());
    }

    private void Cover(Rect[] monitors, WindowShape above)
    {
        nint window = _foreground.Open("video");
        _foreground.Resize(window, above);
        _stage.Cover = new StageCover(monitors, new[] { above });
        _foreground.BringToFront(window);
        RunUiQueue();
        for (int frame = 0; frame < 30; frame++)
        {
            _clock.Tick(0.02);
        }
    }

    private void RunUiQueue()
    {
        while (_uiQueue.TryDequeue(out Action? action))
        {
            action();
        }
    }

    private void Start(bool isSafeMode = false)
    {
        using (var settings = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler()))
        {
            settings.Update(
                s => s with { CompanionServer = true, CompanionPort = _port, AntiCheatSafeMode = isSafeMode });
        }

        _coordinator = new RuntimeCoordinator(
            _keyboard,
            _foreground,
            new FakeFocusSource(),
            _clock,
            new FakePackWatcher(),
            TestSkins.Create(),
            new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler()),
            new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler()),
            new FakeTimeProvider(),
            _sound.Sound,
            _uiQueue.Enqueue,
            () => { },
            _ => _stage,
            _ => new FakeTrayIcon(),
            _ => new FakeSettingsWindow());
        _coordinator.Start();
    }
}
