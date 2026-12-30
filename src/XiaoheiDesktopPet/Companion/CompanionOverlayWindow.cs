using System.Windows.Controls;
using System.Windows.Interop;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Runtime;
using Rectangle = System.Drawing.Rectangle;
using WinForms = System.Windows.Forms;

namespace XiaoheiDesktopPet.Companion;

// The click-through window around the badges and the note of the Desk Stage.
public sealed class CompanionOverlayWindow : Window, ICompanionOverlay
{
    // Room for what the painters draw outside the areas they report.
    private const double EdgeRoom = 12;

    private readonly CompanionStackView _stack;
    private readonly CompanionNoteView _note;
    private readonly TranslateTransform _shift = new();
    private readonly Action<nint> _keepOnTop;
    private Rectangle _desk;
    private Rectangle _screen;

    public CompanionOverlayWindow(CompanionHub companion, Action<nint> keepOnTop)
    {
        _keepOnTop = keepOnTop;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        Focusable = false;
        _stack = new CompanionStackView(companion.Stack);
        _note = new CompanionNoteView(companion.Cues);
        var canvas = new Canvas { RenderTransform = _shift };
        canvas.Children.Add(_stack);
        canvas.Children.Add(_note);
        Content = canvas;
        SourceInitialized += (_, _) =>
        {
            Win32Interop.ConfigureDesktopOverlayWindow(this);
            Win32Interop.SetClickThrough(this, true);
        };
    }

    public void Follow(Rectangle desk)
    {
        if (desk != _desk)
        {
            _desk = desk;
            _screen = WinForms.Screen.FromRectangle(desk).WorkingArea;
        }

        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Rect cat = ToDips(desk, pixelsPerDip);
        Rect screen = ToDips(_screen, pixelsPerDip);
        _stack.Follow(cat, cat.Left + (cat.Width / 2), screen, pixelsPerDip);
        _note.Follow(cat, screen, pixelsPerDip, _stack.ShownBounds);
        Rect shown = _stack.ShownBounds;
        shown.Union(_note.ShownArea);
        if (shown.IsEmpty)
        {
            Hide();
            return;
        }

        shown.Inflate(EdgeRoom, EdgeRoom);
        Left = shown.Left;
        Top = shown.Top;
        Width = shown.Width;
        Height = shown.Height;
        _shift.X = -shown.Left;
        _shift.Y = -shown.Top;
        if (!IsVisible)
        {
            Show();
        }
    }

    public void KeepOnTop()
    {
        // Raising a hidden window would show it.
        if (IsVisible)
        {
            _keepOnTop(new WindowInteropHelper(this).Handle);
        }
    }

    private static Rect ToDips(Rectangle area, double pixelsPerDip) => new(
        area.X / pixelsPerDip, area.Y / pixelsPerDip, area.Width / pixelsPerDip, area.Height / pixelsPerDip);
}
