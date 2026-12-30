using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using XiaoheiDesktopPet.DeskStage;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class DeskFormTests
{
    private const uint WM_CLOSE = 0x0010;

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint window, uint message, nint wParam, nint lParam);

    [Fact]
    public void A_close_request_from_outside_leaves_the_desk_window_to_its_owner()
    {
        StaThread.Run(() =>
        {
            Type type = typeof(DeskStageWindow).Assembly.GetType("XiaoheiDesktopPet.DeskStage.DeskForm", true)!;
            using var form = (Form)Activator.CreateInstance(type)!;

            SendMessage(form.Handle, WM_CLOSE, 0, 0);

            Assert.False(form.IsDisposed);
        });
    }
}
