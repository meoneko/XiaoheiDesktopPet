using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Runtime;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class CompanionClickThroughTests
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x20;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(nint window, int index);

    // The window is given a handle and never shown.
    [Fact]
    public void The_window_lets_the_mouse_through_only_while_it_is_over_a_badge_or_a_note()
    {
        using var dataRoot = new TemporaryDirectory();
        var sessions = new CompanionSessions();
        sessions.Apply(new CompanionEvent("manual", "a", CompanionState.Coding, "demo"), 0);
        using var hub = new CompanionHub(dataRoot.Path, _ => { }, () => 0);
        hub.Stack.Update(sessions.All);
        hub.Cues.Show(new CompanionCue(null, new CompanionNote("chào", IsMilestone: false)), 0);

        StaThread.Run(() =>
        {
            using var settings = new SettingsStore(dataRoot.Path, new ManualDebounceScheduler());
            var window = new MainWindow(new PetWorld(), settings, () => { }, hub);
            IDesktopStage stage = window;
            try
            {
                nint handle = new WindowInteropHelper(window).EnsureHandle();
                stage.Redraw();
                Rect badge = ((Grid)window.Content).Children.OfType<CompanionStackView>().Single().ShownAreas().Single();

                stage.HandlePolledInput(new Point(badge.Left + 2, badge.Top + 2));
                Assert.NotEqual(0, GetWindowLong(handle, GwlExStyle) & WsExTransparent);

                stage.HandlePolledInput(new Point(badge.Left - 2, badge.Top + 2));
                Assert.Equal(0, GetWindowLong(handle, GwlExStyle) & WsExTransparent);

                Rect note = ((Grid)window.Content).Children.OfType<CompanionNoteView>().Single().ShownArea;
                stage.HandlePolledInput(new Point(note.Left + 2, note.Top + 2));
                Assert.NotEqual(0, GetWindowLong(handle, GwlExStyle) & WsExTransparent);
            }
            finally
            {
                stage.Close();
            }
        });
    }
}
