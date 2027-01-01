using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace XiaoheiDesktopPet.DeskStage;

// A native window, because a WPF one cannot be both transparent and clickable around WebView2 (ADR-0007).
internal sealed class DeskForm : Form
{
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WM_CLOSE = 0x0010;
    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int WM_CONTEXTMENU = 0x007B;
    private const int WM_ENTERSIZEMOVE = 0x0231;
    private const int WM_EXITSIZEMOVE = 0x0232;
    private const int WM_HOTKEY = 0x0312;
    private const int MA_NOACTIVATE = 3;

    private Point _locationBeforeMove;

    public bool IsBeingMoved { get; private set; }

    private bool _takesKeyboard;

    // Only while the piano is open; at any other time the window refuses the focus.
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool TakesKeyboard
    {
        get => _takesKeyboard;
        set
        {
            _takesKeyboard = value;
            NativeMethods.SetNoActivate(Handle, !value);
        }
    }

    public event Action? Moved;

    // A right click on a drag region; the page hears of the others.
    public event Action? MenuRequested;

    public event Action? ShortcutPressed;

    public DeskForm()
    {
        Text = "Xiaohei Desk Stage";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        // A double click on a drag region would otherwise fill the screen.
        MaximizeBox = false;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= WS_EX_TOOLWINDOW | (_takesKeyboard ? 0 : WS_EX_NOACTIVATE);
            return parameters;
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Color.Transparent);

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WM_CLOSE:
                // The owner ends the window with Dispose and would not hear that it is gone.
                return;
            case WM_MOUSEACTIVATE when !_takesKeyboard:
                m.Result = MA_NOACTIVATE;
                return;
            case WM_CONTEXTMENU:
                // Not passed on, so Windows shows no window menu of its own.
                MenuRequested?.Invoke();
                return;
            case WM_HOTKEY:
                ShortcutPressed?.Invoke();
                return;
            case WM_ENTERSIZEMOVE:
                IsBeingMoved = true;
                _locationBeforeMove = Location;
                break;
            case WM_EXITSIZEMOVE:
                IsBeingMoved = false;
                // A click on a drag region starts a move too, and must not count as one.
                if (Location != _locationBeforeMove)
                {
                    Moved?.Invoke();
                }

                break;
        }

        base.WndProc(ref m);
    }
}
