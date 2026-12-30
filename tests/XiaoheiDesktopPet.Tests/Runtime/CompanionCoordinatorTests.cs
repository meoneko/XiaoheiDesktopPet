using System;
using System.Collections.Concurrent;
using System.IO;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Input;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Runtime;
using XiaoheiDesktopPet.Settings;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

[Collection(CompanionSockets.Name)]
public sealed class CompanionCoordinatorTests : IDisposable
{
    private readonly FakeDesktopStage _stage = new();
    private readonly FakeFrameClock _clock = new();
    private readonly ConcurrentQueue<Action> _uiQueue = new();
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SoundRig _sound = new();
    private RuntimeCoordinator? _coordinator;

    public void Dispose()
    {
        _coordinator?.Stop();
        _dataRoot.Dispose();
    }

    [Fact]
    public void Out_of_the_box_no_server_runs()
    {
        RuntimeCoordinator coordinator = Start();

        Assert.False(coordinator.Settings.Current.CompanionServer);
        Assert.Equal(27420, coordinator.Settings.Current.CompanionPort);
        Assert.Equal(CompanionServerStatus.Off, coordinator.Companion.Status);
        Assert.False(File.Exists(_dataRoot.File(CompanionToken.FileName)));
    }

    [Fact]
    public void The_switch_and_the_port_apply_at_once()
    {
        RuntimeCoordinator coordinator = Start();
        int first = CompanionWire.FreePort();
        int second = CompanionWire.FreePort();

        coordinator.Settings.Update(s => s with { CompanionServer = true, CompanionPort = first });
        Assert.Equal(first, CompanionBeacon.ReadPort(_dataRoot.Path));
        coordinator.Settings.Update(s => s with { CompanionPort = second });
        Assert.Equal(second, CompanionBeacon.ReadPort(_dataRoot.Path));
        coordinator.Settings.Update(s => s with { CompanionServer = false });

        Assert.Equal(CompanionServerStatus.Off, coordinator.Companion.Status);
        Assert.Empty(CompanionWire.ListenersOn(second));
    }

    [Fact]
    public void It_starts_with_the_app_when_it_was_left_on_and_the_token_stays_out_of_the_settings()
    {
        int port = SaveServerOn(isSafeMode: false);

        RuntimeCoordinator coordinator = Start();
        coordinator.Settings.Update(s => s with { MiniCount = 5 });
        coordinator.Settings.TrySaveNow();

        Assert.Equal(204, Send(port));
        string token = CompanionToken.TryRead(_dataRoot.Path)!;
        Assert.DoesNotContain(token, File.ReadAllText(_dataRoot.File("settings.json")));
    }

    [Fact]
    public void Exit_frees_the_port()
    {
        int port = SaveServerOn(isSafeMode: false);
        RuntimeCoordinator coordinator = Start();

        coordinator.Exit();
        RunUiQueue();

        Assert.Empty(CompanionWire.ListenersOn(port));
        Assert.Null(CompanionBeacon.ReadPort(_dataRoot.Path));
    }

    [Fact]
    public void In_safe_mode_it_keeps_receiving_and_touches_no_input_port()
    {
        int port = SaveServerOn(isSafeMode: false);
        var ports = new TripwirePorts();
        RuntimeCoordinator coordinator = Start(ports);
        coordinator.Settings.Update(s => s with { AntiCheatSafeMode = true });
        ports.IsArmed = true;

        Assert.Equal(204, Send(port));
        _clock.Tick(2);

        Assert.Single(coordinator.Companion.Sessions.All);
        Assert.Equal(0, ports.Trips);
    }

    [Fact]
    public void Launched_in_safe_mode_it_receives_and_touches_no_input_port()
    {
        int port = SaveServerOn(isSafeMode: true);
        var ports = new TripwirePorts { IsArmed = true };

        RuntimeCoordinator coordinator = Start(ports);

        Assert.Equal(204, Send(port));
        _clock.Tick(2);
        Assert.Single(coordinator.Companion.Sessions.All);
        Assert.Equal(0, ports.Trips);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sessions_expire_and_leave_the_stack_while_the_pet_is_not_drawn(bool isSafeMode)
    {
        int port = SaveServerOn(isSafeMode);
        RuntimeCoordinator coordinator = Start();
        if (!isSafeMode)
        {
            coordinator.ToggleStageVisibility();
            RunUiQueue();
        }

        Send(port, "done");
        _clock.Tick(6.4);
        Assert.Single(coordinator.Companion.Stack.Badges);
        _clock.Tick(0.1);

        Assert.Empty(coordinator.Companion.Sessions.All);
        Assert.Empty(coordinator.Companion.Stack.Badges);
    }

    [Fact]
    public void Turning_the_server_off_clears_the_stack()
    {
        int port = SaveServerOn(isSafeMode: false);
        RuntimeCoordinator coordinator = Start();
        Send(port);

        coordinator.Settings.Update(s => s with { CompanionServer = false });

        Assert.Empty(coordinator.Companion.Stack.Badges);
    }

    private int SaveServerOn(bool isSafeMode)
    {
        int port = CompanionWire.FreePort();
        using var settings = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
        settings.Update(s => s with { CompanionServer = true, CompanionPort = port, AntiCheatSafeMode = isSafeMode });
        return port;
    }

    private int Send(int port, string eventName = "coding")
    {
        string token = CompanionToken.TryRead(_dataRoot.Path)!;
        int status = CompanionWire.Send(port, token, CompanionWire.Event(eventName: eventName));
        RunUiQueue();
        return status;
    }

    private void RunUiQueue()
    {
        while (_uiQueue.TryDequeue(out Action? action))
        {
            action();
        }
    }

    private RuntimeCoordinator Start(TripwirePorts? ports = null)
    {
        _coordinator = new RuntimeCoordinator(
            (IKeyboardInput?)ports ?? new FakeKeyboardInput(),
            (IForegroundAppSource?)ports ?? new FakeForegroundApp(),
            (IFocusSource?)ports ?? new FakeFocusSource(),
            _clock,
            new FakePackWatcher(),
            TestSkins.Create(),
            new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler()),
            new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler()),
            new FakeTimeProvider(),
            _sound.Sound,
            _uiQueue.Enqueue,
            () => { },
            _ => (IDesktopStage?)ports ?? _stage,
            _ => new FakeTrayIcon(),
            _ => new FakeSettingsWindow());
        _coordinator.Start();
        return _coordinator;
    }
}
