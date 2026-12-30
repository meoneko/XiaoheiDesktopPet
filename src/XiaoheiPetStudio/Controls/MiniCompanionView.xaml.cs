using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Controls;

/// <summary>
/// Mini Companion tab: imports mini and main special-pose sprites and lets the creator drag
/// the two mini eye sockets. Translates input to <see cref="MiniCompanionController"/>.
/// </summary>
public partial class MiniCompanionView : UserControl
{
    private const int CheckerTileSize = 16;
    private const float EyeHandleRadius = 5f;
    private const float PivotHandleRadius = 6.5f;

    private static readonly CharacterPartKind[] MiniSlots =
    {
        CharacterPartKind.MiniRigBase,
        CharacterPartKind.MiniIdle,
        CharacterPartKind.MiniHappy,
        CharacterPartKind.MiniSleep,
        CharacterPartKind.MiniFly
    };

    private static readonly CharacterPartKind[] MainPoseSlots =
    {
        CharacterPartKind.MainSleep,
        CharacterPartKind.MainFly
    };

    private static readonly SKColor CheckerPrimary = new(0x28, 0x27, 0x30);
    private static readonly SKColor CheckerSecondary = new(0x32, 0x31, 0x3C);
    private static readonly SKColor SocketColor = new(0x52, 0xD1, 0xFF);
    private static readonly SKColor CenterColor = new(0xA6, 0x8C, 0xFF);
    private static readonly SKColor HandleOutline = new(0x16, 0x15, 0x1C);

    private readonly MiniCompanionController _controller = new(new XiaoheiDesktopPet.Contracts.CharacterRigConfig());
    private readonly Dictionary<CharacterPartKind, TextBlock> _slotStatusLabels = new();

    private StudioWorkspaceService? _workspace;
    private SKBitmap? _miniBasePreview;

    public MiniCompanionView()
    {
        InitializeComponent();
        BuildSlotRows(MiniSlotsPanel, MiniSlots);
        BuildSlotRows(MainPoseSlotsPanel, MainPoseSlots);
        UpdateCoordinatesText();
    }

    /// <summary>
    /// Raised after a part override is added or removed so other tabs can refresh their lists.
    /// </summary>
    public event EventHandler? PartOverridesChanged;

    public void AttachWorkspace(StudioWorkspaceService workspace)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        ReloadFromWorkspace();
    }

    public void ReloadFromWorkspace()
    {
        if (_workspace is null)
        {
            return;
        }

        _controller.SyncState(_workspace.RigConfig);
        RefreshMiniBasePreview();
        RefreshSlotStatuses();
        UpdateCoordinatesText();
        MiniCanvas.InvalidateVisual();
    }

    private void BuildSlotRows(Panel host, CharacterPartKind[] kinds)
    {
        foreach (CharacterPartKind kind in kinds)
        {
            var label = new TextBlock
            {
                Text = CharacterPartCatalog.GetDisplayLabel(kind),
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 12
            };
            var status = new TextBlock
            {
                Text = "Chưa có ảnh",
                Foreground = System.Windows.Media.Brushes.Gray,
                FontSize = 11,
                Margin = new Thickness(0, 2, 0, 0)
            };
            _slotStatusLabels[kind] = status;

            CharacterPartKind capturedKind = kind;
            var pickButton = new Button { Content = "Chọn ảnh...", Padding = new Thickness(8, 3, 8, 3) };
            pickButton.Click += (_, _) => PickSlotImage(capturedKind);
            var removeButton = new Button
            {
                Content = "Xóa",
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(6, 0, 0, 0)
            };
            removeButton.Click += (_, _) => RemoveSlotImage(capturedKind);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            buttons.Children.Add(pickButton);
            buttons.Children.Add(removeButton);

            var row = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            row.Children.Add(label);
            row.Children.Add(buttons);
            row.Children.Add(status);
            host.Children.Add(row);
        }
    }

    private void PickSlotImage(CharacterPartKind kind)
    {
        if (_workspace is null)
        {
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = $"Chọn ảnh cho {CharacterPartCatalog.GetDisplayLabel(kind)}",
            Filter = "Tệp ảnh (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp|Tất cả tệp (*.*)|*.*"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            bool removeBackground = RemoveBackgroundCheckBox.IsChecked == true;
            _workspace.SetPartOverride(kind, dialog.FileName, removeBackground);
            ReloadFromWorkspace();
            PartOverridesChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            _slotStatusLabels[kind].Text = $"Lỗi: {ex.Message}";
        }
    }

    private void RemoveSlotImage(CharacterPartKind kind)
    {
        if ((_workspace is not null) && _workspace.RemovePartOverride(kind))
        {
            ReloadFromWorkspace();
            PartOverridesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void RefreshMiniBasePreview()
    {
        _miniBasePreview?.Dispose();
        _miniBasePreview = _workspace?.CreatePartPreview(CharacterPartKind.MiniRigBase);
        MiniEmptyHintText.Visibility = (_miniBasePreview is null) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshSlotStatuses()
    {
        if (_workspace is null)
        {
            return;
        }

        var active = new Dictionary<CharacterPartKind, PartOverrideEntry>();
        foreach (PartOverrideEntry entry in _workspace.GetPartOverrides())
        {
            active[entry.Kind] = entry;
        }

        foreach (KeyValuePair<CharacterPartKind, TextBlock> pair in _slotStatusLabels)
        {
            if (active.TryGetValue(pair.Key, out PartOverrideEntry? entry))
            {
                string mode = entry.RequiresBackgroundRemoval ? "đã tách nền" : "giữ trong suốt";
                pair.Value.Text = $"{Path.GetFileName(entry.SourceFilePath)} ({mode})";
            }
            else
            {
                pair.Value.Text = "Chưa có ảnh";
            }
        }
    }

    private void OnPaintMiniCanvas(object? sender, SKPaintSurfaceEventArgs e)
    {
        SKCanvas canvas = e.Surface.Canvas;
        DrawCheckerboard(canvas, e.Info.Width, e.Info.Height);

        if (_miniBasePreview is null)
        {
            return;
        }

        SKRect imageRect = _controller.ComputeImageRect(
            e.Info.Width,
            e.Info.Height,
            _miniBasePreview.Width,
            _miniBasePreview.Height);

        using (var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true })
        {
            canvas.DrawBitmap(_miniBasePreview, imageRect, paint);
        }

        DrawSocket(canvas, imageRect, MiniHandleKind.LeftEyeCenter, MiniHandleKind.LeftEyeRadius);
        DrawSocket(canvas, imageRect, MiniHandleKind.RightEyeCenter, MiniHandleKind.RightEyeRadius);
        DrawCenterGuide(canvas, imageRect);
    }

    private void DrawSocket(SKCanvas canvas, SKRect imageRect, MiniHandleKind center, MiniHandleKind radius)
    {
        SKPoint centerPoint = _controller.GetHandleCanvasPoint(center, imageRect);
        float rx = (float)(_controller.RigConfig.MiniEyeRx * imageRect.Width);
        float ry = (float)(_controller.RigConfig.MiniEyeRy * imageRect.Height);

        using (var outline = new SKPaint
        {
            Color = SocketColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2f,
            IsAntialias = true
        })
        {
            canvas.DrawOval(centerPoint.X, centerPoint.Y, rx, ry, outline);
        }

        DrawHandleDot(canvas, centerPoint, EyeHandleRadius, SKColors.White);
        DrawHandleDot(canvas, _controller.GetHandleCanvasPoint(radius, imageRect), EyeHandleRadius, SocketColor);
    }

    private void DrawCenterGuide(SKCanvas canvas, SKRect imageRect)
    {
        SKPoint handle = _controller.GetHandleCanvasPoint(MiniHandleKind.CenterX, imageRect);
        using (var dash = SKPathEffect.CreateDash(new[] { 4f, 4f }, 0f))
        using (var line = new SKPaint
        {
            Color = CenterColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.4f,
            PathEffect = dash,
            IsAntialias = true
        })
        {
            canvas.DrawLine(handle.X, imageRect.Top, handle.X, imageRect.Bottom, line);
        }

        DrawHandleDot(canvas, handle, PivotHandleRadius, CenterColor);
    }

    private static void DrawHandleDot(SKCanvas canvas, SKPoint center, float radius, SKColor fill)
    {
        using var fillPaint = new SKPaint { Color = fill, Style = SKPaintStyle.Fill, IsAntialias = true };
        using var strokePaint = new SKPaint
        {
            Color = HandleOutline,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.6f,
            IsAntialias = true
        };
        canvas.DrawCircle(center, radius, fillPaint);
        canvas.DrawCircle(center, radius, strokePaint);
    }

    private static void DrawCheckerboard(SKCanvas canvas, int width, int height)
    {
        canvas.Clear(CheckerPrimary);
        using var paint = new SKPaint { Color = CheckerSecondary, Style = SKPaintStyle.Fill };
        for (int y = 0; y < height; y += CheckerTileSize)
        {
            for (int x = 0; x < width; x += CheckerTileSize)
            {
                if ((((y / CheckerTileSize) + (x / CheckerTileSize)) % 2) == 1)
                {
                    canvas.DrawRect(x, y, CheckerTileSize, CheckerTileSize, paint);
                }
            }
        }
    }

    private void OnMiniCanvasMouseDown(object sender, MouseButtonEventArgs e)
    {
        if ((_miniBasePreview is null) || (e.ChangedButton != MouseButton.Left))
        {
            return;
        }

        SKPoint point = ToCanvasPoint(e.GetPosition(MiniCanvas));
        MiniHandleKind hit = _controller.HitTestHandle(point.X, point.Y, ComputeImageRect());
        if (hit != MiniHandleKind.None)
        {
            _controller.ActiveHandle = hit;
            MiniCanvas.CaptureMouse();
        }
    }

    private void OnMiniCanvasMouseMove(object sender, MouseEventArgs e)
    {
        if ((_miniBasePreview is null) || (_controller.ActiveHandle == MiniHandleKind.None))
        {
            return;
        }

        SKPoint point = ToCanvasPoint(e.GetPosition(MiniCanvas));
        _controller.DragHandle(_controller.ActiveHandle, point.X, point.Y, ComputeImageRect());
        if (_workspace is not null)
        {
            _workspace.RigConfig = _controller.RigConfig;
        }

        UpdateCoordinatesText();
        MiniCanvas.InvalidateVisual();
    }

    private void OnMiniCanvasMouseUp(object sender, MouseButtonEventArgs e)
    {
        _controller.ActiveHandle = MiniHandleKind.None;
        if (MiniCanvas.IsMouseCaptured)
        {
            MiniCanvas.ReleaseMouseCapture();
        }
    }

    private SKRect ComputeImageRect()
    {
        double dpi = GetDpiScale();
        return _controller.ComputeImageRect(
            (float)(MiniCanvas.ActualWidth * dpi),
            (float)(MiniCanvas.ActualHeight * dpi),
            _miniBasePreview?.Width ?? 1,
            _miniBasePreview?.Height ?? 1);
    }

    private SKPoint ToCanvasPoint(Point wpfPoint)
    {
        double dpi = GetDpiScale();
        return new SKPoint((float)(wpfPoint.X * dpi), (float)(wpfPoint.Y * dpi));
    }

    private double GetDpiScale()
    {
        PresentationSource? source = PresentationSource.FromVisual(this);
        return source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
    }

    private void UpdateCoordinatesText()
    {
        XiaoheiDesktopPet.Contracts.CharacterRigConfig rig = _controller.RigConfig;
        MiniCoordinatesText.Text = string.Format(
            CultureInfo.InvariantCulture,
            "CenterX: {0:F2}\nEyeL: ({1:F2}, {2:F2})\nEyeR: ({3:F2}, {4:F2})\nRadius: ({5:F3}, {6:F3})",
            rig.MiniCenterX,
            rig.MiniLeftEyeX,
            rig.MiniLeftEyeY,
            rig.MiniRightEyeX,
            rig.MiniRightEyeY,
            rig.MiniEyeRx,
            rig.MiniEyeRy);
    }
}
