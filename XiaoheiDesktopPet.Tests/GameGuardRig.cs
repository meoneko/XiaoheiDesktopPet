using System;
using System.Collections.Generic;
using System.Linq;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Tests;

// The coordinator on a desktop whose foreground window the test can reshape.
internal sealed class GameGuardRig : IDisposable
{
    private readonly Queue<Action> _uiQueue = new();
    private readonly TemporaryDirectory _dataRoot = new();

    public FakeKeyboardInput Keyboard { get; } = new();
    public FakeForegroundApp Foreground { get; } = new();
    public FakeDesktopStage Stage { get; } = new();
    public FakeFrameClock Clock { get; } = new();
    public SoundRig Sound { get; } = new();
    public RuntimeCoordinator Coordinator { get; private set; } = null!;
    public nint Editor { get; } = FakeForegroundApp.FirstWindow;

    public GameGuardRig()
    {
        Foreground.Resize(Editor, Screens.Windowed(Screens.Primary));
    }

    public void Dispose() => _dataRoot.Dispose();

    public RuntimeCoordinator Start()
    {
        Coordinator = new RuntimeCoordinator(
            Keyboard,
            Foreground,
            new FakeFocusSource { AnswersAtOnce = false },
            Clock,
            new FakePackWatcher(),
            new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler()),
            new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler()),
            new FakeTimeProvider(),
            Sound.Sound,
            _uiQueue.Enqueue,
            () => { },
            _ => Stage,
            _ => new FakeTrayIcon(),
            _ => new FakeSettingsWindow());
        Coordinator.Start();
        return Coordinator;
    }

    public nint Open(WindowShape shape, string processName = "video")
    {
        nint window = Foreground.Open(processName);
        Foreground.Resize(window, shape);
        return window;
    }

    public void SwitchTo(nint window)
    {
        Foreground.BringToFront(window);
        RunUiQueue();
    }

    public void Run(double seconds, double framesPerSecond = 60)
    {
        int frames = (int)Math.Round(seconds * framesPerSecond);
        for (int frame = 0; frame < frames; frame++)
        {
            Clock.Tick(1 / framesPerSecond);
        }
    }

    public void RunUiQueue()
    {
        while (_uiQueue.TryDequeue(out Action? action))
        {
            action();
        }
    }
}
