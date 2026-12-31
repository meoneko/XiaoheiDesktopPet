using System;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Runtime;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class DesktopWindowTests
{
    // Software draws the pet for less across two screens, but not while it types, which it does outside Dual Stage.
    [Fact]
    public void The_pet_window_is_drawn_in_software_only_in_dual_stage()
    {
        using var dataRoot = new TemporaryDirectory();
        using var hub = new CompanionHub(dataRoot.Path, _ => { }, () => 0);

        StaThread.Run(() =>
        {
            using var settings = new SettingsStore(dataRoot.Path, new ManualDebounceScheduler());
            var window = new MainWindow(TestSkins.World(), settings, () => { }, hub);
            try
            {
                IntPtr handle = new WindowInteropHelper(window).EnsureHandle();
                HwndTarget target = HwndSource.FromHwnd(handle)!.CompositionTarget!;
                Assert.Equal(RenderMode.Default, target.RenderMode);

                settings.Update(current => current with { StageMode = StageMode.DualStage });
                Assert.Equal(RenderMode.SoftwareOnly, target.RenderMode);

                settings.Update(current => current with { StageMode = StageMode.DesktopOnly });
                Assert.Equal(RenderMode.Default, target.RenderMode);
            }
            finally
            {
                ((IDesktopStage)window).Close();
            }
        });
    }

    // Windows takes the mouse away for its lock screen and for an elevation prompt; no button release follows.
    [Fact]
    public void A_drag_ends_when_windows_takes_the_mouse_away()
    {
        using var dataRoot = new TemporaryDirectory();
        using var hub = new CompanionHub(dataRoot.Path, _ => { }, () => 0);

        StaThread.Run(() =>
        {
            using var settings = new SettingsStore(dataRoot.Path, new ManualDebounceScheduler());
            var world = TestSkins.World();
            var window = new MainWindow(world, settings, () => { }, hub);
            try
            {
                PetStageCanvas stage = ((Grid)window.Content).Children.OfType<PetStageCanvas>().Single();
                world.BeginPointerInteraction(world.MainCat, new(world.MainCat.X, world.MainCat.CenterY), shiftHeld: false);
                Assert.NotNull(world.ActivePet);

                stage.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount)
                {
                    RoutedEvent = Mouse.LostMouseCaptureEvent
                });

                Assert.Null(world.ActivePet);
                Assert.Equal(PetState.Flying, world.MainCat.State);
            }
            finally
            {
                ((IDesktopStage)window).Close();
            }
        });
    }
}
