using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using SkiaSharp.Views.WPF;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Controls;

/// <summary>
/// Thin WPF view for the Walk Cycle Baker tab. Handles interactive bone pin / eye socket dragging
/// and delegates rendering and baking to <see cref="WalkBakerOverlayRenderer"/> and
/// <see cref="WalkCycleBakerService"/>.
/// </summary>
public partial class WalkBakerView : UserControl
{
    private const float CanvasPadding = 20f;
    private const float HandleHitRadiusPx = 16f;

    private readonly WalkBakerOverlayRenderer _overlayRenderer = new();
    private StudioWorkspaceService? _workspace;
    private WalkCycleBakerService? _bakerService;
    private Action<string>? _reportStatus;
    private SKBitmap? _sourceBitmap;

    private WalkBoneRig _boneRig = new();
    private WalkEyeSocketSpec _eyeSockets = new();
    private SKRect _lastImageDrawRect = SKRect.Empty;
    private DragTarget _activeDragTarget = DragTarget.None;
    private bool _darkBackdrop = true;

    public WalkBakerView()
    {
        InitializeComponent();
    }

    public void Initialize(
        StudioWorkspaceService workspace,
        WalkCycleBakerService bakerService,
        Action<string> reportStatus)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _bakerService = bakerService ?? throw new ArgumentNullException(nameof(bakerService));
        _reportStatus = reportStatus ?? throw new ArgumentNullException(nameof(reportStatus));
    }

    public void SetDarkBackdrop(bool darkBackdrop)
    {
        _darkBackdrop = darkBackdrop;
        SourceCanvas?.InvalidateVisual();
        BakedStripCanvas?.InvalidateVisual();
    }

    public void SyncToWorkspace()
    {
        if (_workspace is null)
        {
            return;
        }

        _workspace.WalkSettings = ReadSettings(_workspace.WalkSettings);
    }

    public WalkProjectSettings ReadSettings(WalkProjectSettings existing)
    {
        return existing with
        {
            BakeMode = CurrentMode,
            BoneRig = _boneRig,
            EyeSockets = _eyeSockets,
            EyeTrackingInWalk = EyeTrackingCheckBox.IsChecked == true,
            RequiresBackgroundRemoval = RemoveBackgroundCheckBox.IsChecked == true,
            FrameCount = ParsePositiveInt(FrameCountTextBox.Text, WalkMeshBakeRequest.DefaultFrameCount),
            Fps = ParsePositiveInt(FpsTextBox.Text, WalkMeshBakeRequest.DefaultFps),
            FrameWidth = ParsePositiveInt(FrameWidthTextBox.Text, WalkMeshBakeRequest.DefaultFrameWidth),
            FrameHeight = ParsePositiveInt(FrameHeightTextBox.Text, WalkMeshBakeRequest.DefaultFrameHeight),
            GridColumns = ParsePositiveInt(GridColumnsTextBox.Text, WalkSheetImportRequest.DefaultColumns),
            GridRows = ParsePositiveInt(GridRowsTextBox.Text, WalkSheetImportRequest.DefaultRows),
            GaitParameters = new System.Collections.Generic.Dictionary<string, double>(existing.GaitParameters),
            OptimizationObjectiveWeights = new System.Collections.Generic.Dictionary<string, double>(
                existing.OptimizationObjectiveWeights)
        };
    }

    public void SyncFromWorkspace()
    {
        if (_workspace is null)
        {
            return;
        }

        WalkProjectSettings settings = _workspace.WalkSettings;
        _boneRig = settings.BoneRig ?? new WalkBoneRig();
        _eyeSockets = settings.EyeSockets ?? new WalkEyeSocketSpec();

        if (settings.BakeMode == WalkBakeMode.SheetImport)
        {
            SheetImportModeRadio.IsChecked = true;
        }
        else
        {
            MeshBoneModeRadio.IsChecked = true;
        }

        EyeTrackingCheckBox.IsChecked = settings.EyeTrackingInWalk;
        RemoveBackgroundCheckBox.IsChecked = settings.RequiresBackgroundRemoval;
        FrameCountTextBox.Text = settings.FrameCount.ToString();
        FpsTextBox.Text = settings.Fps.ToString();
        FrameWidthTextBox.Text = settings.FrameWidth.ToString();
        FrameHeightTextBox.Text = settings.FrameHeight.ToString();
        GridColumnsTextBox.Text = settings.GridColumns.ToString();
        GridRowsTextBox.Text = settings.GridRows.ToString();

        _sourceBitmap?.Dispose();
        _sourceBitmap = _workspace.WalkSourceBitmap?.Copy();
        SourceDropHintText.Visibility = _sourceBitmap is null ? Visibility.Visible : Visibility.Collapsed;
        StripPreviewHintText.Visibility = _workspace.BakedWalkSheet is null
            ? Visibility.Visible
            : Visibility.Collapsed;

        SourceCanvas?.InvalidateVisual();
        BakedStripCanvas?.InvalidateVisual();
    }

    public void DisposeResources()
    {
        _sourceBitmap?.Dispose();
        _sourceBitmap = null;
    }

    private WalkBakeMode CurrentMode => SheetImportModeRadio?.IsChecked == true
        ? WalkBakeMode.SheetImport
        : WalkBakeMode.MeshBone;

    private void OnModeChanged(object sender, RoutedEventArgs e)
    {
        if ((BoneSettingsPanel is null) || (GridSettingsPanel is null))
        {
            return;
        }

        bool isSheetMode = CurrentMode == WalkBakeMode.SheetImport;
        BoneSettingsPanel.Visibility = isSheetMode ? Visibility.Collapsed : Visibility.Visible;
        GridSettingsPanel.Visibility = isSheetMode ? Visibility.Visible : Visibility.Collapsed;
        SourceCanvas?.InvalidateVisual();
    }

    private void OnBrowseWalkSourceClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Chọn ảnh dáng đi hoặc lưới ảnh",
            Filter = "Tệp ảnh (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp|Tất cả tệp (*.*)|*.*"
        };

        if (dialog.ShowDialog() == true)
        {
            LoadSourceImage(dialog.FileName);
        }
    }

    private void OnSourceDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnSourceDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            return;
        }

        if ((e.Data.GetData(DataFormats.FileDrop) is string[] files) && (files.Length > 0))
        {
            LoadSourceImage(files[0]);
        }
    }

    private void LoadSourceImage(string filePath)
    {
        try
        {
            using FileStream stream = File.OpenRead(filePath);
            SKBitmap? decoded = SKBitmap.Decode(stream);
            if ((decoded is null) || (decoded.Width <= 0) || (decoded.Height <= 0))
            {
                ReportStatus($"Không thể giải mã ảnh: {Path.GetFileName(filePath)}");
                return;
            }

            _sourceBitmap?.Dispose();
            _sourceBitmap = decoded;
            if (_workspace is not null)
            {
                _workspace.SetWalkSourceBitmap(decoded, filePath);
                _boneRig = _workspace.WalkSettings.BoneRig;
            }

            SourceDropHintText.Visibility = Visibility.Collapsed;
            SourceCanvas.InvalidateVisual();

            ReportStatus($"Đã nạp ảnh dáng đi ({decoded.Width}x{decoded.Height}px): {Path.GetFileName(filePath)}");
        }
        catch (Exception ex)
        {
            ReportStatus($"Lỗi nạp ảnh dáng đi: {ex.Message}");
        }
    }

    private void OnResetPinsClick(object sender, RoutedEventArgs e)
    {
        _boneRig = new WalkBoneRig();
        _eyeSockets = new WalkEyeSocketSpec();
        SourceCanvas.InvalidateVisual();
        ReportStatus("Đã đặt lại vị trí 6 ghim xương và mắt về mặc định.");
    }

    private void OnPreset2x2Click(object sender, RoutedEventArgs e)
    {
        GridColumnsTextBox.Text = "2";
        GridRowsTextBox.Text = "2";
        SourceCanvas.InvalidateVisual();
    }

    private void OnPreset4x2Click(object sender, RoutedEventArgs e)
    {
        GridColumnsTextBox.Text = "4";
        GridRowsTextBox.Text = "2";
        SourceCanvas.InvalidateVisual();
    }

    private void OnGridDimensionTextChanged(object sender, TextChangedEventArgs e)
    {
        SourceCanvas?.InvalidateVisual();
    }

    private void OnEyeTrackingToggled(object sender, RoutedEventArgs e)
    {
        SourceCanvas?.InvalidateVisual();
    }

    private void OnBakeWalkCycleClick(object sender, RoutedEventArgs e)
    {
        if ((_bakerService is null) || (_workspace is null))
        {
            return;
        }

        if (_sourceBitmap is null)
        {
            ReportStatus("Hãy chọn hoặc kéo thả ảnh dáng đi trước khi nướng.");
            return;
        }

        try
        {
            int frameWidth = ParsePositiveInt(FrameWidthTextBox.Text, WalkMeshBakeRequest.DefaultFrameWidth);
            int frameHeight = ParsePositiveInt(FrameHeightTextBox.Text, WalkMeshBakeRequest.DefaultFrameHeight);
            int fps = ParsePositiveInt(FpsTextBox.Text, WalkMeshBakeRequest.DefaultFps);
            bool removeBg = RemoveBackgroundCheckBox.IsChecked == true;
            bool eyeTracking = EyeTrackingCheckBox.IsChecked == true;

            WalkBakeResult result = CurrentMode == WalkBakeMode.MeshBone
                ? BakeFromMeshInputs(
                    _bakerService, _workspace, _sourceBitmap, frameWidth, frameHeight, fps, removeBg, eyeTracking)
                : BakeFromSheetInputs(
                    _bakerService, _workspace, _sourceBitmap, frameWidth, frameHeight, fps, removeBg, eyeTracking);

            _workspace.SetBakedWalkSheet(result);
            StripPreviewHintText.Visibility = Visibility.Collapsed;
            BakedStripCanvas.InvalidateVisual();

            string eyeSummary = result.Config.EyeTrackingInWalk
                ? $"theo dõi mắt ({result.Config.FrameEyes.Count} khung)"
                : "giữ mắt vẽ tay";
            ReportStatus(
                $"Đã nướng walk_sheet.png ({result.SheetBitmap.Width}x{result.SheetBitmap.Height}px, "
                + $"{result.Config.FrameCount} khung @ {result.Config.Fps} FPS, {eyeSummary}). "
                + "Bấm \"Xuất gói nhân vật\" để lưu.");
        }
        catch (Exception ex)
        {
            ReportStatus($"Lỗi khi nướng chu kỳ bước đi: {ex.Message}");
        }
    }

    private WalkBakeResult BakeFromMeshInputs(
        WalkCycleBakerService bakerService,
        StudioWorkspaceService workspace,
        SKBitmap sourceBitmap,
        int frameWidth,
        int frameHeight,
        int fps,
        bool removeBg,
        bool eyeTracking)
    {
        int frameCount = Math.Clamp(
            ParsePositiveInt(FrameCountTextBox.Text, WalkMeshBakeRequest.DefaultFrameCount),
            WalkMeshBakeRequest.MinFrameCount,
            WalkMeshBakeRequest.MaxFrameCount);
        FrameCountTextBox.Text = frameCount.ToString();

        return bakerService.BakeFromMesh(new WalkMeshBakeRequest
        {
            SourceImage = sourceBitmap,
            BoneRig = _boneRig,
            GaitProfile = workspace.WalkSettings.GaitProfile,
            FrameCount = frameCount,
            Fps = fps,
            FrameWidth = frameWidth,
            FrameHeight = frameHeight,
            RequiresBackgroundRemoval = removeBg,
            EyeTrackingInWalk = eyeTracking,
            EyeSockets = _eyeSockets,
            CleanupOptions = workspace.CleanupOptions
        });
    }

    private WalkBakeResult BakeFromSheetInputs(
        WalkCycleBakerService bakerService,
        StudioWorkspaceService workspace,
        SKBitmap sourceBitmap,
        int frameWidth,
        int frameHeight,
        int fps,
        bool removeBg,
        bool eyeTracking)
    {
        int columns = ParsePositiveInt(GridColumnsTextBox.Text, WalkSheetImportRequest.DefaultColumns);
        int rows = ParsePositiveInt(GridRowsTextBox.Text, WalkSheetImportRequest.DefaultRows);

        return bakerService.BakeFromGridSheet(new WalkSheetImportRequest
        {
            GridSheetImage = sourceBitmap,
            Columns = columns,
            Rows = rows,
            Fps = fps,
            FrameWidth = frameWidth,
            FrameHeight = frameHeight,
            RequiresBackgroundRemoval = removeBg,
            EyeTrackingInWalk = eyeTracking,
            EyeSockets = _eyeSockets,
            CleanupOptions = workspace.CleanupOptions
        });
    }

    private void OnClearBakedWalkClick(object sender, RoutedEventArgs e)
    {
        if (_workspace is null)
        {
            return;
        }

        _workspace.ClearBakedWalkSheet();
        StripPreviewHintText.Visibility = Visibility.Visible;
        BakedStripCanvas.InvalidateVisual();
        ReportStatus("Đã xóa chu kỳ bước đi đã nướng khỏi gói xuất.");
    }

    private void OnSourceMouseDown(object sender, MouseButtonEventArgs e)
    {
        if ((_sourceBitmap is null) || _lastImageDrawRect.IsEmpty)
        {
            return;
        }

        SKPoint canvasPoint = ToCanvasPoint(e.GetPosition(SourceCanvas), SourceCanvas);
        _activeDragTarget = HitTestHandle(canvasPoint);

        if (_activeDragTarget != DragTarget.None)
        {
            SourceCanvas.CaptureMouse();
            UpdateDraggedHandle(canvasPoint);
        }
    }

    private void OnSourceMouseMove(object sender, MouseEventArgs e)
    {
        if ((_activeDragTarget == DragTarget.None) || (e.LeftButton != MouseButtonState.Pressed))
        {
            return;
        }

        SKPoint canvasPoint = ToCanvasPoint(e.GetPosition(SourceCanvas), SourceCanvas);
        UpdateDraggedHandle(canvasPoint);
    }

    private void OnSourceMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_activeDragTarget != DragTarget.None)
        {
            _activeDragTarget = DragTarget.None;
            SourceCanvas.ReleaseMouseCapture();
        }
    }

    private DragTarget HitTestHandle(SKPoint canvasPoint)
    {
        if (EyeTrackingCheckBox.IsChecked == true)
        {
            if (IsNearNormalizedPoint(canvasPoint, new WalkNormalizedPoint(_eyeSockets.LeftX, _eyeSockets.LeftY)))
            {
                return DragTarget.LeftEye;
            }

            if (IsNearNormalizedPoint(canvasPoint, new WalkNormalizedPoint(_eyeSockets.RightX, _eyeSockets.RightY)))
            {
                return DragTarget.RightEye;
            }
        }

        if (CurrentMode != WalkBakeMode.MeshBone)
        {
            return DragTarget.None;
        }

        foreach (WalkBonePinKind kind in Enum.GetValues<WalkBonePinKind>())
        {
            if (IsNearNormalizedPoint(canvasPoint, _boneRig.GetPin(kind)))
            {
                return ToDragTarget(kind);
            }
        }

        return DragTarget.None;
    }

    private void UpdateDraggedHandle(SKPoint canvasPoint)
    {
        if (_lastImageDrawRect.IsEmpty)
        {
            return;
        }

        double u = Math.Clamp((canvasPoint.X - _lastImageDrawRect.Left) / _lastImageDrawRect.Width, 0.0, 1.0);
        double v = Math.Clamp((canvasPoint.Y - _lastImageDrawRect.Top) / _lastImageDrawRect.Height, 0.0, 1.0);
        var normalized = new WalkNormalizedPoint(u, v);

        switch (_activeDragTarget)
        {
            case DragTarget.LeftEye:
                _eyeSockets = _eyeSockets.WithLeftEye(normalized);
                break;
            case DragTarget.RightEye:
                _eyeSockets = _eyeSockets.WithRightEye(normalized);
                break;
            case DragTarget.FrontLeftLeg:
                _boneRig = _boneRig.WithPin(WalkBonePinKind.FrontLeftLeg, normalized);
                break;
            case DragTarget.FrontRightLeg:
                _boneRig = _boneRig.WithPin(WalkBonePinKind.FrontRightLeg, normalized);
                break;
            case DragTarget.BackLeftLeg:
                _boneRig = _boneRig.WithPin(WalkBonePinKind.BackLeftLeg, normalized);
                break;
            case DragTarget.BackRightLeg:
                _boneRig = _boneRig.WithPin(WalkBonePinKind.BackRightLeg, normalized);
                break;
            case DragTarget.Tail:
                _boneRig = _boneRig.WithPin(WalkBonePinKind.Tail, normalized);
                break;
            case DragTarget.Head:
                _boneRig = _boneRig.WithPin(WalkBonePinKind.Head, normalized);
                break;
            default:
                return;
        }

        SourceCanvas.InvalidateVisual();
    }

    private void OnPaintSourceCanvas(object? sender, SKPaintSurfaceEventArgs e)
    {
        int columns = ParsePositiveInt(GridColumnsTextBox.Text, WalkSheetImportRequest.DefaultColumns);
        int rows = ParsePositiveInt(GridRowsTextBox.Text, WalkSheetImportRequest.DefaultRows);

        _lastImageDrawRect = _overlayRenderer.RenderSourceCanvas(
            e.Surface.Canvas,
            e.Info.Width,
            e.Info.Height,
            _darkBackdrop,
            _sourceBitmap,
            CurrentMode,
            _boneRig,
            _eyeSockets,
            EyeTrackingCheckBox.IsChecked == true,
            columns,
            rows,
            CanvasPadding);
    }

    private void OnPaintBakedStripCanvas(object? sender, SKPaintSurfaceEventArgs e)
    {
        _overlayRenderer.RenderBakedStripCanvas(
            e.Surface.Canvas,
            e.Info.Width,
            e.Info.Height,
            _darkBackdrop,
            _workspace?.BakedWalkSheet);
    }

    private bool IsNearNormalizedPoint(SKPoint canvasPoint, WalkNormalizedPoint normalized)
    {
        float px = _lastImageDrawRect.Left + (float)(normalized.X * _lastImageDrawRect.Width);
        float py = _lastImageDrawRect.Top + (float)(normalized.Y * _lastImageDrawRect.Height);
        float dx = canvasPoint.X - px;
        float dy = canvasPoint.Y - py;
        return ((dx * dx) + (dy * dy)) <= (HandleHitRadiusPx * HandleHitRadiusPx);
    }

    private static SKPoint ToCanvasPoint(Point dipPoint, SKElement element)
    {
        double scaleX = (element.ActualWidth > 0) ? (element.CanvasSize.Width / element.ActualWidth) : 1.0;
        double scaleY = (element.ActualHeight > 0) ? (element.CanvasSize.Height / element.ActualHeight) : 1.0;
        return new SKPoint((float)(dipPoint.X * scaleX), (float)(dipPoint.Y * scaleY));
    }

    private static int ParsePositiveInt(string? text, int fallback)
    {
        if (int.TryParse(text, out int value) && (value > 0))
        {
            return value;
        }

        return fallback;
    }

    private static DragTarget ToDragTarget(WalkBonePinKind kind)
    {
        return kind switch
        {
            WalkBonePinKind.FrontLeftLeg => DragTarget.FrontLeftLeg,
            WalkBonePinKind.FrontRightLeg => DragTarget.FrontRightLeg,
            WalkBonePinKind.BackLeftLeg => DragTarget.BackLeftLeg,
            WalkBonePinKind.BackRightLeg => DragTarget.BackRightLeg,
            WalkBonePinKind.Tail => DragTarget.Tail,
            WalkBonePinKind.Head => DragTarget.Head,
            _ => DragTarget.None
        };
    }

    private void ReportStatus(string message)
    {
        _reportStatus?.Invoke(message);
    }

    private enum DragTarget
    {
        None,
        FrontLeftLeg,
        FrontRightLeg,
        BackLeftLeg,
        BackRightLeg,
        Tail,
        Head,
        LeftEye,
        RightEye
    }
}
