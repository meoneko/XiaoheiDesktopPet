using System.Windows;
using SkiaSharp;
using SkiaSharp.Views.Desktop;

namespace XiaoheiPetStudio;

/// <summary>
/// Main editor window shell hosting the SkiaSharp canvas surface.
/// </summary>
public partial class MainWindow : Window
{
    private static readonly SKColor CanvasBackgroundColor = new(0x26, 0x25, 0x2D);

    public MainWindow()
    {
        InitializeComponent();
    }

    private void OnPaintPreviewSurface(object? sender, SKPaintSurfaceEventArgs e)
    {
        e.Surface.Canvas.Clear(CanvasBackgroundColor);
    }
}
