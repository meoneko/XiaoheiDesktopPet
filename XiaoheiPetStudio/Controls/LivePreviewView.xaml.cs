using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Controls;

/// <summary>
/// Interactive 60fps Studio preview tab. Drives <see cref="LivePreviewEngine"/> on a 60fps
/// timer and renders via <see cref="LivePreviewRenderer"/> with dark/light backdrop toggle.
/// </summary>
public partial class LivePreviewView : UserControl
{
    private static readonly TimeSpan TargetFrameInterval = TimeSpan.FromMilliseconds(1000.0 / 60.0);

    private readonly LivePreviewEngine _engine = new();
    private readonly LivePreviewRenderer _renderer = new();
    private readonly PartSplitterService _partSplitter = new();
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _frameClock = new();

    private StudioWorkspaceService? _workspace;
    private SplitPartSet? _cachedSplitParts;
    private SKBitmap? _cachedSleepPose;
    private SKBitmap? _cachedFlyPose;
    private SKBitmap? _cachedMiniBase;
    private SKBitmap? _cachedMiniSleep;
    private SKBitmap? _cachedMiniFly;
    private PreviewAnimationState _miniSubPose = PreviewAnimationState.Idle;

    public LivePreviewView()
    {
        InitializeComponent();

        _timer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TargetFrameInterval
        };
        _timer.Tick += OnPreviewTick;

        IsVisibleChanged += OnVisibilityChanged;
    }

    public void AttachWorkspace(StudioWorkspaceService workspace)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        ReloadAssets();
    }

    public void SetDarkBackdrop(bool isDark)
    {
        PreviewBackdropTheme theme = isDark ? PreviewBackdropTheme.Dark : PreviewBackdropTheme.Light;
        _engine.SetBackdrop(theme);
        if (DarkBackdropRadio is not null)
        {
            DarkBackdropRadio.IsChecked = isDark;
        }

        if (LightBackdropRadio is not null)
        {
            LightBackdropRadio.IsChecked = !isDark;
        }

        LiveCanvas?.InvalidateVisual();
    }

    public void ReloadAssets()
    {
        DisposeCachedBitmaps();
        if (_workspace is null)
        {
            return;
        }

        if ((_workspace.CleanedPreviewBitmap is not null) && _workspace.EnableAutoSplit)
        {
            _cachedSplitParts = _partSplitter.Split(_workspace.CleanedPreviewBitmap, _workspace.SplitBounds);
        }

        _cachedSleepPose = _workspace.CreatePartPreview(CharacterPartKind.MainSleep);
        _cachedFlyPose = _workspace.CreatePartPreview(CharacterPartKind.MainFly);
        _cachedMiniBase = _workspace.CreatePartPreview(CharacterPartKind.MiniRigBase);
        _cachedMiniSleep = _workspace.CreatePartPreview(CharacterPartKind.MiniSleep);
        _cachedMiniFly = _workspace.CreatePartPreview(CharacterPartKind.MiniFly);

        UpdateEmptyHint();
        LiveCanvas?.InvalidateVisual();
    }

    public void DisposeResources()
    {
        _timer.Stop();
        _frameClock.Stop();
        DisposeCachedBitmaps();
    }

    private void OnVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            ReloadAssets();
            _frameClock.Restart();
            _timer.Start();
        }
        else
        {
            _timer.Stop();
            _frameClock.Stop();
        }
    }

    private void OnPreviewTick(object? sender, EventArgs e)
    {
        double delta = _frameClock.Elapsed.TotalSeconds;
        _frameClock.Restart();

        WalkSheetConfig? walkConfig = _workspace?.BakedWalkSheet?.Config;
        LivePreviewFramePose pose = _engine.Step(delta, walkConfig);
        UpdateDetailsText(pose, walkConfig);
        LiveCanvas.InvalidateVisual();
    }

    private void OnPaintLiveCanvas(object? sender, SKPaintSurfaceEventArgs e)
    {
        CharacterRigConfig rig = _workspace?.RigConfig ?? new CharacterRigConfig();
        var assets = new LivePreviewAssetSet
        {
            IdleFallback = _workspace?.CleanedPreviewBitmap,
            SplitParts = _cachedSplitParts,
            SleepPose = _cachedSleepPose,
            FlyPose = _cachedFlyPose,
            WalkSheetBitmap = _workspace?.BakedWalkSheet?.SheetBitmap,
            WalkSheetConfig = _workspace?.BakedWalkSheet?.Config,
            MiniBase = _cachedMiniBase,
            MiniSleep = _cachedMiniSleep,
            MiniFly = _cachedMiniFly,
            MiniSubPose = _miniSubPose
        };

        _renderer.Render(e.Surface.Canvas, e.Info.Width, e.Info.Height, _engine.CurrentPose, rig, assets);
    }

    private void OnLiveCanvasMouseMove(object sender, MouseEventArgs e)
    {
        if ((LiveCanvas.ActualWidth <= 0) || (LiveCanvas.ActualHeight <= 0) || _engine.AutoOrbitCursor)
        {
            return;
        }

        Point pos = e.GetPosition(LiveCanvas);
        float nx = (float)(pos.X / LiveCanvas.ActualWidth);
        float ny = (float)(pos.Y / LiveCanvas.ActualHeight);
        _engine.SetSimulatedCursor(nx, ny);
    }

    private void OnStateRadioChecked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        PreviewAnimationState state = PreviewAnimationState.Idle;
        if (WalkStateRadio.IsChecked == true)
        {
            state = PreviewAnimationState.Walk;
        }
        else if (SleepStateRadio.IsChecked == true)
        {
            state = PreviewAnimationState.Sleep;
        }
        else if (FlyStateRadio.IsChecked == true)
        {
            state = PreviewAnimationState.Fly;
        }
        else if (HappyStateRadio.IsChecked == true)
        {
            state = PreviewAnimationState.Happy;
        }
        else if (MiniStateRadio.IsChecked == true)
        {
            state = PreviewAnimationState.MiniCompanion;
        }

        _engine.SetState(state);
        MiniSubPosePanel.Visibility = (state == PreviewAnimationState.MiniCompanion)
            ? Visibility.Visible
            : Visibility.Collapsed;
        UpdateEmptyHint();
    }

    private void OnMiniSubPoseChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        _miniSubPose = MiniSubPoseComboBox.SelectedIndex switch
        {
            1 => PreviewAnimationState.Sleep,
            2 => PreviewAnimationState.Fly,
            _ => PreviewAnimationState.Idle
        };
    }

    private void OnBackdropRadioChecked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        PreviewBackdropTheme theme = (LightBackdropRadio.IsChecked == true)
            ? PreviewBackdropTheme.Light
            : PreviewBackdropTheme.Dark;
        _engine.SetBackdrop(theme);
        LiveCanvas.InvalidateVisual();
    }

    private void OnAutoOrbitChanged(object sender, RoutedEventArgs e)
    {
        _engine.AutoOrbitCursor = AutoOrbitCheckBox.IsChecked == true;
    }

    private void UpdateEmptyHint()
    {
        bool hasAnyAsset = (_workspace?.CleanedPreviewBitmap is not null)
            || (_workspace?.BakedWalkSheet is not null)
            || (_cachedMiniBase is not null);
        EmptyPreviewHint.Visibility = hasAnyAsset ? Visibility.Collapsed : Visibility.Visible;
    }

    private void UpdateDetailsText(LivePreviewFramePose pose, WalkSheetConfig? walkConfig)
    {
        string walkInfo = (walkConfig is not null)
            ? $"{pose.WalkFrameIndex + 1}/{walkConfig.FrameCount} @ {walkConfig.Fps}fps (EyeTrack={walkConfig.EyeTrackingInWalk})"
            : "Chưa nướng walk_sheet.png";

        PreviewDetailsText.Text = string.Format(
            CultureInfo.InvariantCulture,
            "State: {0}\nBackdrop: {1}\nCursor: ({2:F2}, {3:F2})\nHeadTilt: {4:F1}deg | Tail: {5:F1}deg\nWalk: {6}",
            pose.State,
            pose.Backdrop,
            pose.SimulatedCursorNormalizedX,
            pose.SimulatedCursorNormalizedY,
            pose.HeadTiltDegrees,
            pose.TailWagDegrees,
            walkInfo);
    }

    private void DisposeCachedBitmaps()
    {
        _cachedSplitParts?.Dispose();
        _cachedSplitParts = null;
        _cachedSleepPose?.Dispose();
        _cachedSleepPose = null;
        _cachedFlyPose?.Dispose();
        _cachedFlyPose = null;
        _cachedMiniBase?.Dispose();
        _cachedMiniBase = null;
        _cachedMiniSleep?.Dispose();
        _cachedMiniSleep = null;
        _cachedMiniFly?.Dispose();
        _cachedMiniFly = null;
    }
}
