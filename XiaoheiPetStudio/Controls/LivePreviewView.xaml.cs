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
    private readonly LivePreviewAssetBuilder _assetBuilder = new();
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _frameClock = new();

    private StudioWorkspaceService? _workspace;
    private LivePreviewAssetBundle? _cachedAssetBundle;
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

        _cachedAssetBundle = _assetBuilder.Build(_workspace);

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
        LivePreviewAssetSet baseAssets = _cachedAssetBundle?.Assets ?? new LivePreviewAssetSet();
        var assets = new LivePreviewAssetSet
        {
            IdleFallback = baseAssets.IdleFallback,
            SplitParts = baseAssets.SplitParts,
            SleepPose = baseAssets.SleepPose,
            FlyPose = baseAssets.FlyPose,
            WalkSheetBitmap = _workspace?.BakedWalkSheet?.SheetBitmap ?? baseAssets.WalkSheetBitmap,
            WalkSheetConfig = _workspace?.BakedWalkSheet?.Config ?? baseAssets.WalkSheetConfig,
            MiniBase = baseAssets.MiniBase,
            MiniHappy = baseAssets.MiniHappy,
            MiniSleep = baseAssets.MiniSleep,
            MiniFly = baseAssets.MiniFly,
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
        LivePreviewAssetSet? assets = _cachedAssetBundle?.Assets;
        bool hasAnyAsset = (_workspace?.CleanedPreviewBitmap is not null)
            || (_workspace?.BakedWalkSheet is not null)
            || (assets?.IdleFallback is not null)
            || (assets?.SplitParts is not null)
            || (assets?.MiniBase is not null);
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
        _cachedAssetBundle?.Dispose();
        _cachedAssetBundle = null;
    }
}
