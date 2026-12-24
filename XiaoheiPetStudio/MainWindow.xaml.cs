using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio;

/// <summary>
/// Thin WPF window shell for XiaoheiPetStudio. Delegates image cleanup, part overrides,
/// and atomic character pack export to <see cref="StudioWorkspaceService"/>.
/// </summary>
public partial class MainWindow : Window
{
    private const int CheckerTileSize = 16;
    private const float PreviewPadding = 24f;
    private const int DefaultMaxSize = 320;

    private static readonly SKColor DarkCheckerPrimary = new(0x28, 0x27, 0x30);
    private static readonly SKColor DarkCheckerSecondary = new(0x32, 0x31, 0x3C);
    private static readonly SKColor LightCheckerPrimary = new(0xE8, 0xE8, 0xEC);
    private static readonly SKColor LightCheckerSecondary = new(0xD4, 0xD4, 0xDC);

    private readonly StudioWorkspaceService _workspace;
    private readonly StudioProjectService _projectService = new();
    private string? _currentProjectDirectory;
    private string? _currentBadgeColorHex;

    public MainWindow()
    {
        InitializeComponent();

        var cleanupService = new ImageCleanupService();
        var exporter = new AtomicPackExporter(cleanupService);
        var walkBakerService = new WalkCycleBakerService(cleanupService);
        _workspace = new StudioWorkspaceService(cleanupService, exporter);

        InitializePartChoices();
        OutputFolderTextBox.Text = ResolveDefaultCharactersFolder();
        RefreshExistingPacksList();
        RiggingView.AttachWorkspace(_workspace);
        MiniView.AttachWorkspace(_workspace);
        MiniView.PartOverridesChanged += (_, _) => RefreshPartOverridesList();
        WalkBakerTab.Initialize(_workspace, walkBakerService, message => StatusTextBlock.Text = message);
        LivePreviewTab.AttachWorkspace(_workspace);
    }

    /// <summary>
    /// Loads an existing character pack directory into the Studio workspace and syncs all UI controls.
    /// </summary>
    public void LoadStartupCharacterPack(string characterPackDirectory)
    {
        _currentProjectDirectory = null;
        var loader = new CharacterPackLoaderService();
        LoadedCharacterPackInfo info = loader.LoadIntoWorkspace(characterPackDirectory, _workspace);
        _currentBadgeColorHex = info.BadgeColorHex;

        if (!string.IsNullOrWhiteSpace(info.CharacterId))
        {
            CharacterIdTextBox.Text = info.CharacterId;
        }

        if (!string.IsNullOrWhiteSpace(info.DisplayName))
        {
            DisplayNameTextBox.Text = info.DisplayName;
        }

        if (!string.IsNullOrWhiteSpace(info.OutputRootDirectory))
        {
            OutputFolderTextBox.Text = info.OutputRootDirectory;
        }

        RefreshPartOverridesList();
        RefreshExistingPacksList(info.CharacterId);
        RiggingView.AttachWorkspace(_workspace);
        MiniView.ReloadFromWorkspace();
        LivePreviewTab.ReloadAssets();
        PreviewSurface.InvalidateVisual();

        StatusTextBlock.Text = $"Đã mở gói nhân vật '{info.DisplayName}' ({info.LoadedPartCount} ảnh bộ phận).";
    }

    /// <summary>
    /// Loads a persisted Studio Project directory into the Studio workspace and syncs all UI controls.
    /// </summary>
    public void LoadStartupStudioProject(string projectDirectory)
    {
        StudioProjectOpenResult opened = _projectService.OpenProject(projectDirectory, _workspace);
        _currentProjectDirectory = opened.ProjectDirectory;
        _currentBadgeColorHex = opened.Manifest.BadgeColorHex;

        CharacterIdTextBox.Text = opened.Manifest.CharacterId;
        DisplayNameTextBox.Text = opened.Manifest.DisplayName;
        ApplyCleanupOptionsToInputs(opened.Manifest.CleanupOptions);

        DropHintText.Visibility = _workspace.CleanedPreviewBitmap is null
            ? Visibility.Visible
            : Visibility.Collapsed;

        RefreshPartOverridesList();
        RiggingView.AttachWorkspace(_workspace);
        MiniView.ReloadFromWorkspace();
        WalkBakerTab.SyncFromWorkspace();
        LivePreviewTab.ReloadAssets();
        PreviewSurface.InvalidateVisual();

        StatusTextBlock.Text =
            $"Đã mở dự án '{opened.Manifest.DisplayName}' ({opened.LoadedPartOverrideCount} bộ phận ghi đè).";
    }

    protected override void OnClosed(EventArgs e)
    {
        LivePreviewTab.DisposeResources();
        WalkBakerTab.DisposeResources();
        _workspace.Dispose();
        base.OnClosed(e);
    }

    private void OnStudioTabSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Ignore bubbled selection events from inner ComboBox/ListBox controls.
        if (!ReferenceEquals(e.OriginalSource, StudioTabs))
        {
            return;
        }

        // Rig coordinates are shared through the workspace; re-sync each tab so edits are never overwritten.
        RiggingView.AttachWorkspace(_workspace);
        MiniView.ReloadFromWorkspace();
        LivePreviewTab.ReloadAssets();
    }

    private void InitializePartChoices()
    {
        var choices = new List<PartKindChoice>();
        foreach (CharacterPartKind kind in Enum.GetValues<CharacterPartKind>())
        {
            choices.Add(new PartKindChoice(kind));
        }

        PartKindComboBox.ItemsSource = choices;
        PartKindComboBox.SelectedIndex = 0;
    }

    private static string ResolveDefaultCharactersFolder()
    {
        string[] candidateRoots =
        {
            Environment.CurrentDirectory,
            AppContext.BaseDirectory
        };

        foreach (string root in candidateRoots)
        {
            var current = new DirectoryInfo(root);
            for (int depth = 0; (current is not null) && (depth < 6); depth++)
            {
                string candidate = Path.Combine(current.FullName, "Assets", "Characters");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }

                current = current.Parent;
            }
        }

        return Path.Combine(AppContext.BaseDirectory, "Assets", "Characters");
    }

    private void RefreshExistingPacksList(string? selectCharacterId = null)
    {
        var packIds = new List<string>();
        string root = OutputFolderTextBox.Text;
        if (Directory.Exists(root))
        {
            foreach (string dir in Directory.GetDirectories(root))
            {
                string name = Path.GetFileName(dir);
                if (!string.IsNullOrWhiteSpace(name))
                {
                    packIds.Add(name);
                }
            }
        }

        packIds.Sort(StringComparer.OrdinalIgnoreCase);
        ExistingPacksComboBox.ItemsSource = packIds;

        if (!string.IsNullOrWhiteSpace(selectCharacterId))
        {
            int match = packIds.FindIndex(id => string.Equals(id, selectCharacterId, StringComparison.OrdinalIgnoreCase));
            if (match >= 0)
            {
                ExistingPacksComboBox.SelectedIndex = match;
                return;
            }
        }

        if (packIds.Count > 0)
        {
            ExistingPacksComboBox.SelectedIndex = 0;
        }
    }

    private void OnOpenSelectedPackClick(object sender, RoutedEventArgs e)
    {
        if (ExistingPacksComboBox.SelectedItem is not string characterId)
        {
            StatusTextBlock.Text = "Chưa có gói nhân vật nào trong thư mục thư viện.";
            return;
        }

        string packDir = Path.Combine(OutputFolderTextBox.Text, characterId);
        if (!Directory.Exists(packDir))
        {
            StatusTextBlock.Text = $"Không tìm thấy thư mục gói: {packDir}";
            return;
        }

        try
        {
            LoadStartupCharacterPack(packDir);
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"Không thể mở gói '{characterId}': {ex.Message}";
        }
    }

    private void OnOpenProjectClick(object sender, RoutedEventArgs e)
    {
        OpenFolderDialog dialog = CreateOpenFolderDialog(
            "Chọn thư mục Studio Project",
            _currentProjectDirectory,
            StudioProjectService.ResolveDefaultProjectsRoot());

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            LoadStartupStudioProject(dialog.FolderName);
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"Không thể mở dự án: {ex.Message}";
        }
    }

    private void OnSaveProjectClick(object sender, RoutedEventArgs e)
    {
        string? targetDir = _currentProjectDirectory;
        if (string.IsNullOrWhiteSpace(targetDir))
        {
            string defaultRoot = StudioProjectService.ResolveDefaultProjectsRoot();
            string charId = string.IsNullOrWhiteSpace(CharacterIdTextBox.Text)
                ? StudioProjectManifest.DefaultCharacterId
                : CharacterIdTextBox.Text.Trim();
            string suggestedDir = Path.Combine(defaultRoot, charId);

            OpenFolderDialog dialog = CreateOpenFolderDialog(
                "Chọn thư mục lưu Studio Project (ngoài thư mục Characters)",
                suggestedDir,
                defaultRoot);

            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            targetDir = dialog.FolderName;
        }

        try
        {
            _workspace.RefreshPreview(ReadCleanupOptionsFromInputs());
            WalkBakerTab.SyncToWorkspace();
            StudioProjectManifest manifest = _projectService.SaveProject(
                targetDir,
                _workspace,
                CharacterIdTextBox.Text,
                DisplayNameTextBox.Text,
                badgeColorHex: _currentBadgeColorHex,
                charactersRootDirectory: OutputFolderTextBox.Text);
            _currentProjectDirectory = Path.GetFullPath(targetDir);

            StatusTextBlock.Text = $"Đã lưu Studio Project '{manifest.DisplayName}' tại: {_currentProjectDirectory}";
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"Không thể lưu dự án: {ex.Message}";
        }
    }

    private static OpenFolderDialog CreateOpenFolderDialog(string title, params string?[] preferredDirectories)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title
        };

        foreach (string? candidate in preferredDirectories)
        {
            if (!string.IsNullOrWhiteSpace(candidate) && Directory.Exists(candidate))
            {
                dialog.InitialDirectory = candidate;
                break;
            }
        }

        return dialog;
    }

    private void OnBrowseRawImageClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Chọn ảnh nhân vật gốc",
            Filter = "Tệp ảnh (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp|Tất cả tệp (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) == true)
        {
            LoadRawImageFile(dialog.FileName);
        }
    }

    private void OnCanvasDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private void OnCanvasDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            return;
        }

        if ((e.Data.GetData(DataFormats.FileDrop) is string[] files) && (files.Length > 0))
        {
            LoadRawImageFile(files[0]);
        }
    }

    private void LoadRawImageFile(string filePath)
    {
        try
        {
            _workspace.RefreshPreview(ReadCleanupOptionsFromInputs());
            _workspace.LoadRawImage(filePath);

            DropHintText.Visibility = Visibility.Collapsed;
            PreviewSurface.InvalidateVisual();
            RiggingView.AttachWorkspace(_workspace);
            WalkBakerTab.SyncFromWorkspace();
            LivePreviewTab.ReloadAssets();

            SKBitmap? preview = _workspace.CleanedPreviewBitmap;
            if (preview is not null)
            {
                StatusTextBlock.Text =
                    $"Đã nạp và tách nền ảnh gốc ({preview.Width}x{preview.Height}px): {Path.GetFileName(filePath)}";
            }
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"Không thể nạp ảnh: {ex.Message}";
        }
    }

    private void OnApplyCleanupClick(object sender, RoutedEventArgs e)
    {
        try
        {
            ImageCleanupOptions options = ReadCleanupOptionsFromInputs();
            _workspace.RefreshPreview(options);
            PreviewSurface.InvalidateVisual();
            RiggingView.RefreshCanvas();

            SKBitmap? preview = _workspace.CleanedPreviewBitmap;
            StatusTextBlock.Text = preview is not null
                ? $"Đã cập nhật xem trước ({preview.Width}x{preview.Height}px)."
                : "Đã lưu thông số lọc nền. Hãy kéo thả ảnh gốc để xem trước.";
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"Thông số lọc nền không hợp lệ: {ex.Message}";
        }
    }

    private void OnBrowseOutputFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Chọn thư mục lưu thư viện nhân vật"
        };

        if (Directory.Exists(OutputFolderTextBox.Text))
        {
            dialog.InitialDirectory = OutputFolderTextBox.Text;
        }

        if (dialog.ShowDialog(this) == true)
        {
            OutputFolderTextBox.Text = dialog.FolderName;
            RefreshExistingPacksList();
        }
    }

    private void OnPickPartOverrideClick(object sender, RoutedEventArgs e)
    {
        if (PartKindComboBox.SelectedItem is not PartKindChoice choice)
        {
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = $"Chọn ảnh cho {choice.DisplayLabel}",
            Filter = "Tệp ảnh (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp|Tất cả tệp (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            bool removeBg = PartRemoveBgCheckBox.IsChecked == true;
            _workspace.SetPartOverride(choice.Kind, dialog.FileName, removeBg);
            RefreshPartOverridesList();
            StatusTextBlock.Text = $"Đã gắn bộ phận {choice.DisplayLabel}: {Path.GetFileName(dialog.FileName)}";
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"Không thể nạp bộ phận: {ex.Message}";
        }
    }

    private void OnRemovePartOverrideClick(object sender, RoutedEventArgs e)
    {
        if (PartKindComboBox.SelectedItem is not PartKindChoice choice)
        {
            return;
        }

        if (_workspace.RemovePartOverride(choice.Kind))
        {
            RefreshPartOverridesList();
            StatusTextBlock.Text = $"Đã xóa ghi đè bộ phận {choice.DisplayLabel}.";
        }
    }

    private void OnExportPackClick(object sender, RoutedEventArgs e)
    {
        try
        {
            _workspace.RefreshPreview(ReadCleanupOptionsFromInputs());
            CharacterPackExportResult result = _workspace.ExportPack(
                CharacterIdTextBox.Text,
                DisplayNameTextBox.Text,
                OutputFolderTextBox.Text,
                _currentBadgeColorHex);

            if (!string.IsNullOrWhiteSpace(_currentProjectDirectory))
            {
                _projectService.MarkLatestRunExported(_currentProjectDirectory);
            }

            RefreshExistingPacksList(CharacterIdTextBox.Text);
            StatusTextBlock.Text =
                $"Xuất thành công {result.ExportedFiles.Count} tệp vào: {result.CharacterDirectory}";
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"Lỗi khi xuất gói nhân vật: {ex.Message}";
        }
    }

    private void OnBackdropChanged(object sender, RoutedEventArgs e)
    {
        bool darkBackdrop = DarkBackdropCheckBox?.IsChecked != false;
        if (PreviewSurface is not null)
        {
            PreviewSurface.InvalidateVisual();
        }

        RiggingView?.SetDarkBackdrop(darkBackdrop);
        WalkBakerTab?.SetDarkBackdrop(darkBackdrop);
    }

    private void RefreshPartOverridesList()
    {
        var lines = new List<string>();
        foreach (PartOverrideEntry entry in _workspace.GetPartOverrides())
        {
            string mode = entry.RequiresBackgroundRemoval ? "tách nền" : "giữ trong suốt";
            lines.Add($"{entry.DisplayLabel} ({entry.FileName}, {mode})");
        }

        PartOverridesListBox.ItemsSource = lines;
    }

    private void ApplyCleanupOptionsToInputs(ImageCleanupOptions? options)
    {
        if (options is null)
        {
            return;
        }

        int maxSize = options.TargetMaxWidth ?? options.TargetMaxHeight ?? DefaultMaxSize;
        MaxSizeTextBox.Text = maxSize.ToString();
        ToleranceTextBox.Text = options.BackgroundColorTolerance.ToString();
        AntiHaloPassesTextBox.Text = options.AntiHaloPasses.ToString();
    }

    private ImageCleanupOptions ReadCleanupOptionsFromInputs()
    {
        ImageCleanupOptions existing = _workspace.CleanupOptions;
        int maxSize = ParsePositiveInt(MaxSizeTextBox.Text, DefaultMaxSize);
        int tolerance = ParseNonNegativeInt(ToleranceTextBox.Text, ImageCleanupOptions.DefaultBackgroundColorTolerance);
        int antiHaloPasses = ParseNonNegativeInt(AntiHaloPassesTextBox.Text, ImageCleanupOptions.DefaultAntiHaloPasses);

        return new ImageCleanupOptions
        {
            BackgroundColorTolerance = tolerance,
            AntiHaloPasses = antiHaloPasses,
            AntiHaloColorTolerance = existing.AntiHaloColorTolerance,
            AlphaCutoff = existing.AlphaCutoff,
            SkipBackgroundRemoval = existing.SkipBackgroundRemoval,
            CropToContentBounds = existing.CropToContentBounds,
            CropPaddingPixels = existing.CropPaddingPixels,
            TargetMaxWidth = maxSize,
            TargetMaxHeight = maxSize
        };
    }

    private static int ParsePositiveInt(string text, int fallback)
    {
        if (int.TryParse(text, out int value) && (value > 0))
        {
            return value;
        }

        return fallback;
    }

    private static int ParseNonNegativeInt(string text, int fallback)
    {
        if (int.TryParse(text, out int value) && (value >= 0))
        {
            return value;
        }

        return fallback;
    }

    private void OnPaintPreviewSurface(object? sender, SKPaintSurfaceEventArgs e)
    {
        SKCanvas canvas = e.Surface.Canvas;
        int width = e.Info.Width;
        int height = e.Info.Height;

        bool darkBackdrop = DarkBackdropCheckBox?.IsChecked != false;
        DrawCheckerboard(canvas, width, height, darkBackdrop);

        SKBitmap? preview = _workspace.CleanedPreviewBitmap;
        if (preview is null)
        {
            return;
        }

        float availableWidth = Math.Max(1f, width - (PreviewPadding * 2f));
        float availableHeight = Math.Max(1f, height - (PreviewPadding * 2f));
        float scale = Math.Min(availableWidth / preview.Width, availableHeight / preview.Height);

        float drawWidth = preview.Width * scale;
        float drawHeight = preview.Height * scale;
        float left = (width - drawWidth) / 2f;
        float top = (height - drawHeight) / 2f;

        using var paint = new SKPaint
        {
            FilterQuality = SKFilterQuality.High,
            IsAntialias = true
        };
        canvas.DrawBitmap(preview, new SKRect(left, top, left + drawWidth, top + drawHeight), paint);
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
