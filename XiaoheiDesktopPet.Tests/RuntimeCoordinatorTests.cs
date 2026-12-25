using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class RuntimeCoordinatorTests
{
    private const double FrameSeconds = 0.030;

    private readonly FakeKeyboardInput _keyboard = new();
    private readonly FakeFrameClock _clock = new();
    private readonly FakePackWatcher _packs = new();
    private readonly FakeDesktopStage _stage = new();
    private readonly FakeTrayIcon _tray = new();
    private readonly Queue<Action> _uiQueue = new();
    private int _shutdownCount;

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

        for (int frame = 0; frame < 4; frame++)
        {
            _clock.Tick(0.1);
        }

        Assert.Equal(2, _stage.KeepOnTopCount);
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

    private RuntimeCoordinator StartCoordinator()
    {
        RuntimeCoordinator coordinator = CreateCoordinator(_ => _stage);
        coordinator.Start();
        return coordinator;
    }

    private RuntimeCoordinator CreateCoordinator(
        Func<RuntimeCoordinator, IDesktopStage>? createStage,
        Func<RuntimeCoordinator, IDisposable>? createTray = null)
    {
        var coordinator = new RuntimeCoordinator(
            _keyboard,
            _clock,
            _packs,
            _uiQueue.Enqueue,
            () => _shutdownCount++,
            createStage,
            createTray ?? (_ => _tray));
        coordinator.World.Sound.Enabled = false;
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
