using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Headless session state and orchestration service for XiaoheiPetStudio ingestion and export.
/// Keeps WPF views thin by owning bitmap lifecycle, cleanup previews, part overrides, and export.
/// </summary>
public sealed class StudioWorkspaceService : IDisposable
{
    private readonly ImageCleanupService _cleanupService;
    private readonly AtomicPackExporter _exporter;
    private readonly SilhouetteCalibrationEstimator _calibrationEstimator = new();
    private readonly CalibrationGridRenderer _calibrationGridRenderer = new();

    private Dictionary<CharacterPartKind, (SKBitmap Bitmap, PartOverrideEntry Entry)> _partOverrides = new();
    private StudioWorkSnapshot? _savedWork;
    private DateTime? _manifestWriteTimeUtc;
    private SKBitmap? _rawSourceBitmap;
    private SKRectI _characterArea;
    private SKBitmap? _cleanedPreviewBitmap;
    private SKBitmap? _walkSourceBitmap;
    private WalkBakeResult? _bakedWalkSheet;
    private bool _disposed;

    public StudioWorkspaceService(ImageCleanupService cleanupService, AtomicPackExporter exporter)
    {
        _cleanupService = cleanupService ?? throw new ArgumentNullException(nameof(cleanupService));
        _exporter = exporter ?? throw new ArgumentNullException(nameof(exporter));
    }

    public string? RawSourcePath { get; private set; }
    public SKBitmap? RawSourceBitmap => _rawSourceBitmap;
    public SKBitmap? CleanedPreviewBitmap => _cleanedPreviewBitmap;
    public string? WalkSourcePath { get; private set; }
    public SKBitmap? WalkSourceBitmap => _walkSourceBitmap;
    public ImageCleanupOptions CleanupOptions { get; private set; } = new()
    {
        TargetMaxWidth = 320,
        TargetMaxHeight = 320
    };

    public CharacterRigConfig RigConfig { get; set; } = new();
    public PartSplitBounds SplitBounds { get; set; } = new();
    public bool EnableAutoSplit { get; set; } = true;
    public bool FillEyeSocketsSclera { get; set; } = true;
    public string ScleraColorHex { get; set; } = CharacterPackExportRequest.DefaultScleraColorHex;
    public WalkProjectSettings WalkSettings { get; set; } = new();
    public WalkBakeResult? BakedWalkSheet => _bakedWalkSheet;
    public CalibrationEstimateResult? LastCalibrationEstimate { get; private set; }
    public WalkBoneRig? LastWalkRigEstimate { get; private set; }
    public bool HasUnsavedWork => (_savedWork == null) || !_savedWork.IsSameWorkAs(TakeSnapshot());

    internal bool IsFrom(DateTime manifestWriteTimeUtc) => _manifestWriteTimeUtc == manifestWriteTimeUtc;

    internal void MarkSaved(DateTime manifestWriteTimeUtc)
    {
        _manifestWriteTimeUtc = manifestWriteTimeUtc;
        _savedWork = TakeSnapshot();
    }

    internal StudioWorkspaceService CreateEmpty() => new(_cleanupService, _exporter);

    /// <summary>
    /// Takes over everything <paramref name="loaded"/> holds and leaves it the old content to dispose, so a load
    /// that fails halfway never touches the open work.
    /// </summary>
    internal void ReplaceWith(StudioWorkspaceService loaded)
    {
        ThrowIfDisposed();

        (_rawSourceBitmap, loaded._rawSourceBitmap) = (loaded._rawSourceBitmap, _rawSourceBitmap);
        (_cleanedPreviewBitmap, loaded._cleanedPreviewBitmap) = (loaded._cleanedPreviewBitmap, _cleanedPreviewBitmap);
        (_walkSourceBitmap, loaded._walkSourceBitmap) = (loaded._walkSourceBitmap, _walkSourceBitmap);
        (_bakedWalkSheet, loaded._bakedWalkSheet) = (loaded._bakedWalkSheet, _bakedWalkSheet);
        (_partOverrides, loaded._partOverrides) = (loaded._partOverrides, _partOverrides);

        RawSourcePath = loaded.RawSourcePath;
        WalkSourcePath = loaded.WalkSourcePath;
        CleanupOptions = loaded.CleanupOptions;
        RigConfig = loaded.RigConfig;
        SplitBounds = loaded.SplitBounds;
        EnableAutoSplit = loaded.EnableAutoSplit;
        FillEyeSocketsSclera = loaded.FillEyeSocketsSclera;
        ScleraColorHex = loaded.ScleraColorHex;
        WalkSettings = loaded.WalkSettings;
        LastCalibrationEstimate = loaded.LastCalibrationEstimate;
        LastWalkRigEstimate = loaded.LastWalkRigEstimate;
        _manifestWriteTimeUtc = loaded._manifestWriteTimeUtc;
        _savedWork = loaded._savedWork;
        _characterArea = loaded._characterArea;
    }

    private StudioWorkSnapshot TakeSnapshot()
        => new(this, CleanupOptions, WalkSettings, characterId: string.Empty, displayName: string.Empty);

    public void SetBakedWalkSheet(WalkBakeResult result)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(result);

        if (!ReferenceEquals(_bakedWalkSheet, result))
        {
            _bakedWalkSheet?.Dispose();
            _bakedWalkSheet = result;
        }
    }

    public void ClearBakedWalkSheet()
    {
        ThrowIfDisposed();
        _bakedWalkSheet?.Dispose();
        _bakedWalkSheet = null;
    }

    public void LoadRawImage(string filePath)
    {
        ThrowIfDisposed();

        SKBitmap decoded = DecodeBitmapFromFile(filePath);
        _rawSourceBitmap?.Dispose();
        _rawSourceBitmap = decoded;
        RawSourcePath = filePath;

        RefreshPreview(CleanupOptions);
        EstimateAndApplyCalibration(applyToWorkspace: true);
    }

    public CalibrationEstimateResult? EstimateAndApplyCalibration(bool applyToWorkspace = true)
    {
        ThrowIfDisposed();
        if (_cleanedPreviewBitmap is null)
        {
            LastCalibrationEstimate = null;
            return null;
        }

        CalibrationEstimateResult estimate = _calibrationEstimator.EstimateFromFrontCharacter(_cleanedPreviewBitmap);
        LastCalibrationEstimate = estimate;

        if (applyToWorkspace)
        {
            SplitBounds = estimate.SplitBounds;
            RigConfig = estimate.RigConfig;
            // A walk picture has pins of its own, which say nothing about this one.
            if (_walkSourceBitmap is null)
            {
                WalkSettings = WalkSettings.WithBoneRig(estimate.WalkRig);
            }
        }

        return estimate;
    }

    public SKBitmap? RenderCalibrationGrid(bool includeEstimate = true)
    {
        ThrowIfDisposed();
        SKBitmap? source = _cleanedPreviewBitmap ?? _rawSourceBitmap;
        if (source is null)
        {
            return null;
        }

        CalibrationEstimateResult? overlay = includeEstimate ? LastCalibrationEstimate : null;
        return _calibrationGridRenderer.Render(source, overlay);
    }

    public SKBitmap? RenderWalkCalibrationGrid(bool includeEstimate = true)
    {
        ThrowIfDisposed();
        if (_walkSourceBitmap is null)
        {
            return null;
        }

        CalibrationEstimateResult? overlay = includeEstimate
            ? new CalibrationEstimateResult
            {
                SplitBounds = SplitBounds,
                RigConfig = RigConfig,
                WalkRig = LastWalkRigEstimate ?? WalkSettings.BoneRig
            }
            : null;
        return _calibrationGridRenderer.Render(_walkSourceBitmap, overlay);
    }

    public void ClearRawSource()
    {
        ThrowIfDisposed();
        _rawSourceBitmap?.Dispose();
        _rawSourceBitmap = null;
        _cleanedPreviewBitmap?.Dispose();
        _cleanedPreviewBitmap = null;
        RawSourcePath = null;
    }

    public void LoadWalkSourceImage(string filePath)
    {
        ThrowIfDisposed();

        SKBitmap decoded = DecodeBitmapFromFile(filePath);
        _walkSourceBitmap?.Dispose();
        _walkSourceBitmap = decoded;
        WalkSourcePath = filePath;
        WalkBoneRig estimated = _calibrationEstimator.EstimateWalkPins(decoded);
        LastWalkRigEstimate = estimated;
        WalkSettings = WalkSettings.WithBoneRig(estimated);
    }

    public void SetWalkSourceBitmap(SKBitmap bitmap, string? sourcePath = null)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(bitmap);

        if (!ReferenceEquals(_walkSourceBitmap, bitmap))
        {
            _walkSourceBitmap?.Dispose();
            _walkSourceBitmap = bitmap.Copy();
        }

        WalkSourcePath = sourcePath;
        if (_walkSourceBitmap is not null)
        {
            WalkBoneRig estimated = _calibrationEstimator.EstimateWalkPins(_walkSourceBitmap);
            LastWalkRigEstimate = estimated;
            WalkSettings = WalkSettings.WithBoneRig(estimated);
        }
    }

    public void ClearWalkSource()
    {
        ThrowIfDisposed();
        _walkSourceBitmap?.Dispose();
        _walkSourceBitmap = null;
        WalkSourcePath = null;
    }

    public void RefreshPreview(ImageCleanupOptions options)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(options);

        CleanupOptions = options;
        _cleanedPreviewBitmap?.Dispose();
        _cleanedPreviewBitmap = null;

        if (_rawSourceBitmap is not null)
        {
            _cleanedPreviewBitmap = _cleanupService.Process(_rawSourceBitmap, options, out _characterArea);
        }
    }

    public void SetPartOverride(CharacterPartKind kind, string filePath, bool requiresBackgroundRemoval)
    {
        ThrowIfDisposed();

        SKBitmap decoded = DecodeBitmapFromFile(filePath);
        if (_partOverrides.TryGetValue(kind, out var existing))
        {
            existing.Bitmap.Dispose();
        }

        var entry = new PartOverrideEntry(kind, filePath, requiresBackgroundRemoval);
        _partOverrides[kind] = (decoded, entry);
    }

    public bool RemovePartOverride(CharacterPartKind kind)
    {
        ThrowIfDisposed();

        if (!_partOverrides.TryGetValue(kind, out var existing))
        {
            return false;
        }

        existing.Bitmap.Dispose();
        _partOverrides.Remove(kind);
        return true;
    }

    public void ClearPartOverrides()
    {
        ThrowIfDisposed();

        foreach (var item in _partOverrides.Values)
        {
            item.Bitmap.Dispose();
        }

        _partOverrides.Clear();
    }

    /// <summary>
    /// Builds a cleaned (de-fringed when requested) preview of an imported part override.
    /// Returns null when no override exists. The caller owns and disposes the returned bitmap.
    /// </summary>
    public SKBitmap? CreatePartPreview(CharacterPartKind kind)
    {
        ThrowIfDisposed();

        if (!_partOverrides.TryGetValue(kind, out var existing))
        {
            return null;
        }

        var part = new PartImageSource(existing.Bitmap, existing.Entry.RequiresBackgroundRemoval);
        return _cleanupService.ProcessPart(kind, part, CleanupOptions, _rawSourceBitmap, _characterArea);
    }

    public SKBitmap? GetPartOverrideBitmap(CharacterPartKind kind)
    {
        ThrowIfDisposed();
        return _partOverrides.TryGetValue(kind, out var existing) ? existing.Bitmap : null;
    }

    public IReadOnlyList<PartOverrideEntry> GetPartOverrides()
    {
        ThrowIfDisposed();

        var result = new List<PartOverrideEntry>(_partOverrides.Count);
        foreach (var item in _partOverrides.Values)
        {
            result.Add(item.Entry);
        }

        return result;
    }

    public CharacterPackExportResult ExportPack(
        string characterId,
        string displayName,
        string outputRootDirectory,
        string? badgeColorHex = null)
    {
        ThrowIfDisposed();

        var partSources = new Dictionary<CharacterPartKind, PartImageSource>(_partOverrides.Count);
        foreach (var pair in _partOverrides)
        {
            partSources[pair.Key] = new PartImageSource(
                pair.Value.Bitmap,
                pair.Value.Entry.RequiresBackgroundRemoval);
        }

        var request = new CharacterPackExportRequest
        {
            CharacterId = characterId,
            DisplayName = displayName,
            BadgeColorHex = string.IsNullOrWhiteSpace(badgeColorHex)
                ? CharacterPackExportRequest.DefaultBadgeColorHex
                : badgeColorHex,
            OutputRootDirectory = outputRootDirectory,
            RawSourceImage = _rawSourceBitmap,
            PartOverrides = partSources,
            SplitBounds = EnableAutoSplit ? SplitBounds : null,
            RigConfig = RigConfig,
            FillEyeSocketsSclera = FillEyeSocketsSclera,
            ScleraColorHex = ScleraColorHex,
            WalkSheet = _bakedWalkSheet?.Config,
            WalkSheetBitmap = _bakedWalkSheet?.SheetBitmap,
            CleanupOptions = CleanupOptions
        };

        return _exporter.Export(request);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _rawSourceBitmap?.Dispose();
        _rawSourceBitmap = null;
        _cleanedPreviewBitmap?.Dispose();
        _cleanedPreviewBitmap = null;
        _walkSourceBitmap?.Dispose();
        _walkSourceBitmap = null;
        _bakedWalkSheet?.Dispose();
        _bakedWalkSheet = null;

        foreach (var item in _partOverrides.Values)
        {
            item.Bitmap.Dispose();
        }

        _partOverrides.Clear();
    }

    private static SKBitmap DecodeBitmapFromFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            throw new FileNotFoundException("Image file could not be found.", filePath);
        }

        using FileStream stream = File.OpenRead(filePath);
        SKBitmap? decoded = SKBitmap.Decode(stream);
        if ((decoded is null) || (decoded.Width <= 0) || (decoded.Height <= 0))
        {
            throw new InvalidDataException($"Unable to decode image file: {filePath}");
        }

        return decoded;
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(StudioWorkspaceService));
        }
    }
}
