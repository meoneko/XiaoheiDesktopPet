using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Controls;

/// <summary>
/// Interactive SkiaSharp rigging and visual part-splitting view.
/// Translates WPF pointer and input events to <see cref="RiggingCanvasController"/>.
/// </summary>
public partial class RiggingCanvasView : UserControl
{
    private const int CheckerTileSize = 16;
    private const double ZoomStepFactor = 1.15;

    private static readonly SKColor DarkCheckerPrimary = new(0x28, 0x27, 0x30);
    private static readonly SKColor DarkCheckerSecondary = new(0x32, 0x31, 0x3C);
    private static readonly SKColor LightCheckerPrimary = new(0xE8, 0xE8, 0xEC);
    private static readonly SKColor LightCheckerSecondary = new(0xD4, 0xD4, 0xDC);

    private readonly RiggingCanvasController _controller = new(new CharacterRigConfig(), new PartSplitBounds());
    private readonly RiggingCanvasOverlayRenderer _overlayRenderer = new();

    private StudioWorkspaceService? _workspace;
    private bool _darkBackdrop = true;
    private bool _suppressPaletteEvents;
    private bool _isPanning;
    private Point _lastPointerPos;

    public RiggingCanvasView()
    {
        InitializeComponent();
        SyncInputsFromController();
    }

    public void AttachWorkspace(StudioWorkspaceService workspace)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _controller.SyncState(workspace.RigConfig, workspace.SplitBounds);
        EnableAutoSplitCheckBox.IsChecked = workspace.EnableAutoSplit;
        SyncInputsFromController();
        RefreshCanvas();
    }

    public void SetDarkBackdrop(bool darkBackdrop)
    {
        _darkBackdrop = darkBackdrop;
        RigCanvas.InvalidateVisual();
    }

    public void RefreshCanvas()
    {
        bool hasPreview = _workspace?.CleanedPreviewBitmap is not null;
        EmptyHintText.Visibility = hasPreview ? Visibility.Collapsed : Visibility.Visible;
        UpdateCoordinatesSummary();
        RigCanvas.InvalidateVisual();
    }

    private void OnPaintRigCanvas(object? sender, SKPaintSurfaceEventArgs e)
    {
        SKCanvas canvas = e.Surface.Canvas;
        int width = e.Info.Width;
        int height = e.Info.Height;

        DrawCheckerboard(canvas, width, height, _darkBackdrop);

        SKBitmap? preview = _workspace?.CleanedPreviewBitmap;
        if (preview is null)
        {
            return;
        }

        SKRect imageRect = _controller.ComputeImageRect(width, height, preview.Width, preview.Height);
        using (var paint = new SKPaint
        {
            FilterQuality = SKFilterQuality.High,
            IsAntialias = true
        })
        {
            canvas.DrawBitmap(preview, imageRect, paint);
        }

        _overlayRenderer.Render(canvas, _controller, imageRect);
    }

    private void OnRigCanvasMouseWheel(object sender, MouseWheelEventArgs e)
    {
        double factor = e.Delta > 0 ? ZoomStepFactor : (1.0 / ZoomStepFactor);
        _controller.ZoomBy(factor);
        UpdateZoomStatus();
        RigCanvas.InvalidateVisual();
    }

    private void OnRigCanvasMouseDown(object sender, MouseButtonEventArgs e)
    {
        SKBitmap? preview = _workspace?.CleanedPreviewBitmap;
        if (preview is null)
        {
            return;
        }

        Point pos = e.GetPosition(RigCanvas);
        _lastPointerPos = pos;
        SKPoint canvasPt = ToCanvasPoint(pos);
        SKRect imageRect = ComputeCurrentImageRect(preview);

        if (e.ChangedButton == MouseButton.Left)
        {
            RigHandleKind hit = _controller.HitTestHandle(canvasPt.X, canvasPt.Y, imageRect);
            if (hit != RigHandleKind.None)
            {
                _controller.ActiveHandle = hit;
                RigCanvas.CaptureMouse();
                return;
            }
        }

        if ((e.ChangedButton == MouseButton.Middle)
            || (e.ChangedButton == MouseButton.Right)
            || (e.ChangedButton == MouseButton.Left))
        {
            _isPanning = true;
            RigCanvas.CaptureMouse();
        }
    }

    private void OnRigCanvasMouseMove(object sender, MouseEventArgs e)
    {
        SKBitmap? preview = _workspace?.CleanedPreviewBitmap;
        if (preview is null)
        {
            return;
        }

        Point pos = e.GetPosition(RigCanvas);
        if (_controller.ActiveHandle != RigHandleKind.None)
        {
            SKPoint canvasPt = ToCanvasPoint(pos);
            SKRect imageRect = ComputeCurrentImageRect(preview);
            _controller.DragHandle(_controller.ActiveHandle, canvasPt.X, canvasPt.Y, imageRect);
            PushControllerStateToWorkspace();
            UpdateCoordinatesSummary();
            RigCanvas.InvalidateVisual();
            return;
        }

        if (_isPanning)
        {
            double dpiScale = GetDpiScale();
            float dx = (float)((pos.X - _lastPointerPos.X) * dpiScale);
            float dy = (float)((pos.Y - _lastPointerPos.Y) * dpiScale);
            _lastPointerPos = pos;
            _controller.PanBy(dx, dy);
            RigCanvas.InvalidateVisual();
        }
    }

    private void OnRigCanvasMouseUp(object sender, MouseButtonEventArgs e)
    {
        _controller.ActiveHandle = RigHandleKind.None;
        _isPanning = false;
        if (RigCanvas.IsMouseCaptured)
        {
            RigCanvas.ReleaseMouseCapture();
        }
    }

    private void OnResetViewClick(object sender, RoutedEventArgs e)
    {
        _controller.ResetView();
        UpdateZoomStatus();
        RigCanvas.InvalidateVisual();
    }

    private void OnAutoSplitToggled(object sender, RoutedEventArgs e)
    {
        if (_workspace is not null)
        {
            _workspace.EnableAutoSplit = EnableAutoSplitCheckBox.IsChecked == true;
        }
    }

    private void OnGuideVisibilityChanged(object sender, RoutedEventArgs e)
    {
        _controller.ShowSplitGuides = ShowSplitGuidesCheckBox?.IsChecked != false;
        _controller.ShowRigGuides = ShowRigGuidesCheckBox?.IsChecked != false;
        RigCanvas?.InvalidateVisual();
    }

    private void OnPaletteHexChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressPaletteEvents)
        {
            return;
        }

        _controller.UpdatePalette(
            EyelidHexTextBox.Text,
            IrisHexTextBox.Text,
            PupilHexTextBox.Text,
            BlushHexTextBox.Text);

        PushControllerStateToWorkspace();
        UpdateSwatches();
        RigCanvas.InvalidateVisual();
    }

    private void PushControllerStateToWorkspace()
    {
        if (_workspace is null)
        {
            return;
        }

        _workspace.RigConfig = _controller.RigConfig;
        _workspace.SplitBounds = _controller.SplitBounds;
    }

    private void SyncInputsFromController()
    {
        _suppressPaletteEvents = true;
        try
        {
            CharacterRigConfig rig = _controller.RigConfig;
            EyelidHexTextBox.Text = rig.EyelidColorHex;
            IrisHexTextBox.Text = rig.IrisColorHex;
            PupilHexTextBox.Text = rig.PupilColorHex;
            BlushHexTextBox.Text = rig.BlushColorHex;
            UpdateSwatches();
            UpdateCoordinatesSummary();
            UpdateZoomStatus();
        }
        finally
        {
            _suppressPaletteEvents = false;
        }
    }

    private void UpdateSwatches()
    {
        CharacterRigConfig rig = _controller.RigConfig;
        EyelidSwatch.Background = CreateSwatchBrush(rig.EyelidColorHex);
        IrisSwatch.Background = CreateSwatchBrush(rig.IrisColorHex);
        PupilSwatch.Background = CreateSwatchBrush(rig.PupilColorHex);
        BlushSwatch.Background = CreateSwatchBrush(rig.BlushColorHex);
    }

    private static Brush CreateSwatchBrush(string hex)
    {
        if (SKColor.TryParse(hex, out SKColor sk))
        {
            var brush = new SolidColorBrush(Color.FromRgb(sk.Red, sk.Green, sk.Blue));
            brush.Freeze();
            return brush;
        }

        return Brushes.Transparent;
    }

    private void UpdateZoomStatus()
    {
        int zoomPercent = (int)Math.Round(_controller.Zoom * 100.0);
        ZoomStatusText.Text = $"Phóng: {zoomPercent}% | Cuộn chuột để phóng to, kéo nền để di chuyển";
    }

    private void UpdateCoordinatesSummary()
    {
        CharacterRigConfig r = _controller.RigConfig;
        PartSplitBounds s = _controller.SplitBounds;
        CultureInfo inv = CultureInfo.InvariantCulture;

        CoordinatesSummaryText.Text = string.Format(
            inv,
            "CenterX: {0:F2} | Neck: ({1:F2}, {2:F2})\n"
            + "Tail: ({3:F2}, {4:F2})\n"
            + "EarL: ({5:F2}, {6:F2}) | EarR: ({7:F2}, {8:F2})\n"
            + "EyeL: ({9:F2}, {10:F2}) | EyeR: ({11:F2}, {12:F2})\n"
            + "EyeR: ({13:F3}, {14:F3})\n"
            + "Split HeadY: {15:F2} | EarY: {16:F2} | TailX: {17:F2}",
            r.MainCenterX,
            r.NeckPivotX,
            r.NeckPivotY,
            r.TailPivotX,
            r.TailPivotY,
            r.EarLeftPivotX,
            r.EarLeftPivotY,
            r.EarRightPivotX,
            r.EarRightPivotY,
            r.MainLeftEyeX,
            r.MainLeftEyeY,
            r.MainRightEyeX,
            r.MainRightEyeY,
            r.MainEyeRx,
            r.MainEyeRy,
            s.HeadBottomY,
            s.EarBottomY,
            s.TailSplitX);
    }

    private SKRect ComputeCurrentImageRect(SKBitmap preview)
    {
        double dpi = GetDpiScale();
        float canvasW = (float)(RigCanvas.ActualWidth * dpi);
        float canvasH = (float)(RigCanvas.ActualHeight * dpi);
        return _controller.ComputeImageRect(canvasW, canvasH, preview.Width, preview.Height);
    }

    private SKPoint ToCanvasPoint(Point wpfPoint)
    {
        double dpi = GetDpiScale();
        return new SKPoint((float)(wpfPoint.X * dpi), (float)(wpfPoint.Y * dpi));
    }

    private double GetDpiScale()
    {
        PresentationSource? source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is not null)
        {
            return source.CompositionTarget.TransformToDevice.M11;
        }

        return 1.0;
    }

    private static void DrawCheckerboard(SKCanvas canvas, int width, int height, bool darkBackdrop)
    {
        SKColor primary = darkBackdrop ? DarkCheckerPrimary : LightCheckerPrimary;
        SKColor secondary = darkBackdrop ? DarkCheckerSecondary : LightCheckerSecondary;

        canvas.Clear(primary);
        using var paint = new SKPaint
        {
            Color = secondary,
            Style = SKPaintStyle.Fill
        };

        for (int y = 0; y < height; y += CheckerTileSize)
        {
            int rowIndex = y / CheckerTileSize;
            for (int x = 0; x < width; x += CheckerTileSize)
            {
                int colIndex = x / CheckerTileSize;
                if (((rowIndex + colIndex) % 2) == 1)
                {
                    canvas.DrawRect(x, y, CheckerTileSize, CheckerTileSize, paint);
                }
            }
        }
    }
}
