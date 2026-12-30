using System;
using System.Windows;
using XiaoheiDesktopPet.Platform;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class GameGuardDetectionTests : IDisposable
{
    private readonly GameGuardRig _rig = new();

    public static TheoryData<string, WindowShape> Fullscreen => new()
    {
        { "primary screen", Screens.Fullscreen(Screens.Primary) },
        { "screen to the left", Screens.Fullscreen(Screens.Left) },
        { "screen above", Screens.Fullscreen(Screens.Above) },
        { "larger than the screen", new(new Rect(-10, -10, 1940, 1100), Screens.Primary, Screens.AppClass) },
        { "full screen from maximized", new(Screens.Primary, Screens.Primary, Screens.AppClass, IsMaximized: true) }
    };

    public static TheoryData<string, WindowShape> NotFullscreen => new()
    {
        { "windowed", Screens.Windowed(Screens.Primary) },
        { "maximized", Screens.Maximized(Screens.Primary, taskbarHeight: 40) },
        { "maximized, hiding taskbar", Screens.Maximized(Screens.Primary, taskbarHeight: 0) },
        { "maximized to the left, hiding taskbar", Screens.Maximized(Screens.Left, taskbarHeight: 0) },
        { "one screen's size across two", new(new Rect(-960, 0, 1920, 1080), Screens.Primary, Screens.AppClass) },
        { "small window on a negative screen", Screens.Windowed(Screens.Left) },
        { "desktop", Screens.Fullscreen(Screens.Primary, "Progman") },
        { "desktop behind icons", Screens.Fullscreen(Screens.Left, "WorkerW") },
        { "taskbar", Screens.Fullscreen(Screens.Primary, "Shell_TrayWnd") },
        { "second taskbar", Screens.Fullscreen(Screens.Left, "Shell_SecondaryTrayWnd") },
        { "Start, Search or lock screen", Screens.Fullscreen(Screens.Primary, "Windows.UI.Core.CoreWindow") },
        { "task switcher, Windows 11", Screens.Fullscreen(Screens.Primary, "XamlExplorerHostIslandWindow") },
        { "task switcher, Windows 10", Screens.Fullscreen(Screens.Primary, "MultitaskingViewFrame") },
        { "the pet's own overlay", new(Screens.Primary, Screens.Primary, "HwndWrapper", IsOwnProcess: true) },
        { "no window", default }
    };

    public void Dispose() => _rig.Dispose();

    [Theory]
    [MemberData(nameof(Fullscreen))]
    public void A_window_covering_a_whole_screen_stops_the_pet_raising_itself(string name, WindowShape shape)
    {
        _rig.Start();
        _rig.SwitchTo(_rig.Open(shape));
        int raised = _rig.Stage.KeepOnTopCount;

        _rig.Run(seconds: 1);

        Assert.True(raised == _rig.Stage.KeepOnTopCount, name);
    }

    [Theory]
    [MemberData(nameof(NotFullscreen))]
    public void Anything_else_in_front_leaves_the_pet_raising_itself(string name, WindowShape shape)
    {
        _rig.Start();
        _rig.SwitchTo(_rig.Open(shape));
        int raised = _rig.Stage.KeepOnTopCount;

        _rig.Run(seconds: 1);

        Assert.True(_rig.Stage.KeepOnTopCount > raised, name);
    }
}
