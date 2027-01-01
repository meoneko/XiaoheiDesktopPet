using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace XiaoheiDesktopPet.DeskStage;

// The wand that hangs from the pointer. It takes no click, scroll or focus and shows in no taskbar, and the
// pointer of Windows is left as it is: with the pet gone, only the wand is gone.
internal sealed class WandForm : Form
{
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const uint SWP_NOSIZE = 0x0001;
    // The order of windows has one owner; the wand only moves.
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint ULW_ALPHA = 0x00000002;
    private const byte AC_SRC_ALPHA = 0x01;

    // The drawing at 100% scale, and the point of it that sits on the pointer.
    private static readonly Size Drawing = new(72, 104);
    private static readonly Point Hotspot = new(58, 4);

    private int _dpi;

    public bool IsUp { get; private set; }

    public WandForm()
    {
        Text = "Xiaohei Teaser Wand";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |=
                WS_EX_TOPMOST | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_NOACTIVATE;
            return parameters;
        }
    }

    // Called under a per-monitor thread context, in pixels of the screen.
    public void Follow(Point pointer, int dpi)
    {
        if (dpi != _dpi)
        {
            _dpi = dpi;
            Draw(dpi / 96f);
        }

        float scale = dpi / 96f;
        SetWindowPos(
            Handle, 0,
            pointer.X - (int)(Hotspot.X * scale), pointer.Y - (int)(Hotspot.Y * scale), 0, 0,
            SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        IsUp = true;
    }

    public void Conceal()
    {
        if (IsUp)
        {
            IsUp = false;
            ShowWindow(Handle, 0);
        }
    }

    private void Draw(float scale)
    {
        var size = new Size((int)(Drawing.Width * scale), (int)(Drawing.Height * scale));
        using var bitmap = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        using (Graphics canvas = Graphics.FromImage(bitmap))
        {
            canvas.SmoothingMode = SmoothingMode.AntiAlias;
            canvas.ScaleTransform(scale, scale);
            canvas.TranslateTransform(Hotspot.X, Hotspot.Y);
            using var stick = new Pen(Color.FromArgb(138, 90, 52), 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var thread = new Pen(Color.FromArgb(110, 110, 110), 1.5f);
            canvas.DrawLine(stick, 0, 2, -30, 30);
            canvas.DrawBezier(thread, -30, 30, -42, 38, -38, 48, -36, 58);
            canvas.TranslateTransform(-36, 58);
            DrawFeather(canvas, 32, Color.FromArgb(244, 63, 94));
            DrawFeather(canvas, -28, Color.FromArgb(250, 204, 21));
            DrawFeather(canvas, 2, Color.FromArgb(34, 211, 238));
            using var bead = new SolidBrush(Color.FromArgb(251, 146, 60));
            canvas.FillEllipse(bead, -6, -6, 12, 12);
        }

        Show(bitmap, size);
    }

    private static void DrawFeather(Graphics canvas, float angle, Color color)
    {
        GraphicsState upright = canvas.Save();
        canvas.RotateTransform(angle);
        using var fill = new SolidBrush(color);
        using var rim = new Pen(Color.FromArgb(255, 248, 232), 1f);
        canvas.FillEllipse(fill, -5.5f, 0, 11, 36);
        canvas.DrawEllipse(rim, -5.5f, 0, 11, 36);
        canvas.Restore(upright);
    }

    // A layered window takes its picture with its transparency, so no edge of it is ever a colour of its own.
    private void Show(Bitmap bitmap, Size size)
    {
        nint screen = GetDC(0);
        nint memory = CreateCompatibleDC(screen);
        nint picture = bitmap.GetHbitmap(Color.FromArgb(0));
        nint previous = SelectObject(memory, picture);
        var source = default(Point);
        var blend = new BlendFunction { SourceConstantAlpha = 255, AlphaFormat = AC_SRC_ALPHA };
        UpdateLayeredWindow(Handle, screen, 0, ref size, memory, ref source, 0, ref blend, ULW_ALPHA);
        SelectObject(memory, previous);
        DeleteObject(picture);
        DeleteDC(memory);
        _ = ReleaseDC(0, screen);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlendFunction
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int command);

    [DllImport("user32.dll")]
    private static extern bool UpdateLayeredWindow(
        nint window, nint screen, nint position, ref Size size, nint source, ref Point sourcePosition,
        int key, ref BlendFunction blend, uint flags);

    [DllImport("user32.dll")]
    private static extern nint GetDC(nint window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(nint window, nint deviceContext);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleDC(nint deviceContext);

    [DllImport("gdi32.dll")]
    private static extern nint SelectObject(nint deviceContext, nint handle);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint handle);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint deviceContext);
}
