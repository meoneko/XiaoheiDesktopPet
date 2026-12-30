using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Persists and loads self-contained Studio Project directories (manifest, raw source artwork,
/// part overrides, baked walk sheet, and rolling <c>runs</c> artifacts) separately from runtime
/// Character Packs.
/// </summary>
public sealed class StudioProjectService
{
    public const int DefaultMaxUnpinnedRuns = StudioRunHistoryStore.DefaultMaxUnpinnedRuns;
    public const string DefaultProjectsFolderName = "StudioProjects";
    public const string SourcesFolderName = "sources";
    public const string PartOverridesFolderName = "parts";
    public const string RunsFolderName = StudioRunHistoryStore.RunsFolderName;
    public const string RawSourceFileName = "raw-source.png";
    public const string WalkSourceFileName = "walk-source.png";
    public const string BakedWalkSheetFileName = "walk-sheet-baked.png";

    // From src/<project>/bin/<configuration>/<framework>/win-x64/publish up to the root of the repository.
    private const int MaxDirectorySearchDepth = 8;
    private const string AssetsFolderName = "Assets";
    private const string CharactersFolderName = "Characters";
    private const string CharactersPathSegment = "/Assets/Characters";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly Func<DateTimeOffset> _utcNowProvider;
    private readonly StudioRunHistoryStore _runHistory;

    public StudioProjectService(Func<DateTimeOffset>? utcNowProvider = null)
    {
        _utcNowProvider = utcNowProvider ?? (() => DateTimeOffset.UtcNow);
        _runHistory = new StudioRunHistoryStore(_utcNowProvider);
    }

    public static string ResolveDefaultProjectsRoot()
    {
        string[] candidateRoots =
        {
            Environment.CurrentDirectory,
            AppContext.BaseDirectory
        };

        foreach (string root in candidateRoots)
        {
            var current = new DirectoryInfo(root);
            for (int depth = 0; (current is not null) && (depth < MaxDirectorySearchDepth); depth++)
            {
                string charactersDir = Path.Combine(current.FullName, AssetsFolderName, CharactersFolderName);
                if (Directory.Exists(charactersDir))
                {
                    return Path.Combine(current.FullName, DefaultProjectsFolderName);
                }

                current = current.Parent;
            }
        }

        return Path.Combine(AppContext.BaseDirectory, DefaultProjectsFolderName);
    }

    public static bool IsStudioProjectDirectory(string? directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath) || !Directory.Exists(directoryPath))
        {
            return false;
        }

        return File.Exists(Path.Combine(directoryPath, StudioProjectManifest.ManifestFileName));
    }

    public static void ValidateProjectDirectoryOutsideCharactersRoot(
        string projectDirectory,
        string? charactersRootDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(projectDirectory))
        {
            throw new ArgumentException("Project directory cannot be empty.", nameof(projectDirectory));
        }

        string normalizedProject = NormalizeDirectoryPath(projectDirectory);
        if (!string.IsNullOrWhiteSpace(charactersRootDirectory))
        {
            string normalizedCharactersRoot = NormalizeDirectoryPath(charactersRootDirectory);
            if (IsSameOrSubdirectory(normalizedProject, normalizedCharactersRoot))
            {
                throw new InvalidOperationException(
                    $"Studio Project directory '{projectDirectory}' must reside outside "
                    + $"the runtime characters root '{charactersRootDirectory}'.");
            }
        }

        string slashNormalized = normalizedProject.Replace('\\', '/');
        if (slashNormalized.EndsWith(CharactersPathSegment, StringComparison.OrdinalIgnoreCase)
            || slashNormalized.Contains(CharactersPathSegment + "/", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Studio Project directory '{projectDirectory}' must reside outside runtime Assets/Characters.");
        }
    }

    public StudioProjectManifest SaveProject(
        string projectDirectory,
        StudioWorkspaceService workspace,
        string characterId,
        string displayName,
        string? badgeColorHex = null,
        string? charactersRootDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ValidateProjectDirectoryOutsideCharactersRoot(projectDirectory, charactersRootDirectory);

        string fullProjectDir = Path.GetFullPath(projectDirectory);
        string sourcesDir = Path.Combine(fullProjectDir, SourcesFolderName);
        string partsDir = Path.Combine(sourcesDir, PartOverridesFolderName);
        string runsDir = Path.Combine(fullProjectDir, RunsFolderName);

        Directory.CreateDirectory(fullProjectDir);
        Directory.CreateDirectory(sourcesDir);
        Directory.CreateDirectory(partsDir);
        Directory.CreateDirectory(runsDir);

        DateTimeOffset nowUtc = _utcNowProvider();
        StudioProjectManifest? existingManifest = TryReadManifest(fullProjectDir);
        DateTimeOffset createdUtc = existingManifest?.CreatedUtc ?? nowUtc;

        string? rawRelativePath = SaveOptionalBitmapAsPng(
            fullProjectDir,
            workspace.RawSourceBitmap,
            RawSourceFileName);
        string? walkRelativePath = SaveOptionalBitmapAsPng(
            fullProjectDir,
            workspace.WalkSourceBitmap,
            WalkSourceFileName);
        string? bakedWalkRelativePath = SaveOptionalBitmapAsPng(
            fullProjectDir,
            workspace.BakedWalkSheet?.SheetBitmap,
            BakedWalkSheetFileName);

        List<StudioProjectPartOverrideRecord> partRecords = SavePartOverrides(
            fullProjectDir,
            partsDir,
            workspace,
            existingManifest);

        WalkProjectSettings persistedWalkSettings = workspace.WalkSettings with
        {
            SourceImageRelativePath = walkRelativePath,
            BakedWalkSheetRelativePath = bakedWalkRelativePath,
            BakedWalkSheetConfig = workspace.BakedWalkSheet?.Config
        };

        string? rawOriginalFileName = ResolveOriginalRawFileName(
            fullProjectDir,
            workspace.RawSourcePath,
            existingManifest?.RawSourceOriginalFileName);

        var manifest = new StudioProjectManifest
        {
            FormatVersion = StudioProjectManifest.CurrentFormatVersion,
            CharacterId = string.IsNullOrWhiteSpace(characterId)
                ? StudioProjectManifest.DefaultCharacterId
                : characterId.Trim(),
            DisplayName = string.IsNullOrWhiteSpace(displayName)
                ? StudioProjectManifest.DefaultDisplayName
                : displayName.Trim(),
            BadgeColorHex = string.IsNullOrWhiteSpace(badgeColorHex)
                ? CharacterPackExportRequest.DefaultBadgeColorHex
                : badgeColorHex.Trim(),
            CreatedUtc = createdUtc,
            UpdatedUtc = nowUtc,
            RawSourceRelativePath = rawRelativePath,
            RawSourceOriginalFileName = rawOriginalFileName,
            CleanupOptions = workspace.CleanupOptions,
            SplitBounds = workspace.SplitBounds,
            EnableAutoSplit = workspace.EnableAutoSplit,
            RigConfig = workspace.RigConfig,
            FillEyeSocketsSclera = workspace.FillEyeSocketsSclera,
            ScleraColorHex = workspace.ScleraColorHex,
            PartOverrides = partRecords,
            WalkSettings = persistedWalkSettings
        };

        string manifestPath = Path.Combine(fullProjectDir, StudioProjectManifest.ManifestFileName);
        AtomicFileWriter.WriteJson(manifestPath, manifest, JsonOptions);
        workspace.MarkSaved(File.GetLastWriteTimeUtc(manifestPath));
        return manifest;
    }

    public static bool IsNewerOnDisk(string projectDirectory, StudioWorkspaceService workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        string manifestPath = Path.Combine(projectDirectory, StudioProjectManifest.ManifestFileName);
        return File.Exists(manifestPath) && !workspace.IsFrom(File.GetLastWriteTimeUtc(manifestPath));
    }

    public StudioProjectOpenResult OpenProject(string projectDirectory, StudioWorkspaceService workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);

        if (string.IsNullOrWhiteSpace(projectDirectory))
        {
            throw new ArgumentException("Project directory cannot be empty.", nameof(projectDirectory));
        }

        string fullProjectDir = Path.GetFullPath(projectDirectory);
        string manifestPath = Path.Combine(fullProjectDir, StudioProjectManifest.ManifestFileName);
        if (!File.Exists(manifestPath))
        {
            throw new FileNotFoundException("Studio project manifest could not be found.", manifestPath);
        }

        // Before the text is read, so a save in between still counts as newer.
        DateTime readTimeUtc = File.GetLastWriteTimeUtc(manifestPath);
        string json = File.ReadAllText(manifestPath);
        StudioProjectManifest manifest = JsonSerializer.Deserialize<StudioProjectManifest>(json, JsonOptions)
            ?? throw new InvalidDataException($"Unable to parse Studio project manifest: {manifestPath}");

        using StudioWorkspaceService loaded = workspace.CreateEmpty();

        // Apply persisted cleanup options BEFORE loading raw image so initial cleanup & calibration use them.
        ImageCleanupOptions persistedCleanup = manifest.CleanupOptions ?? new ImageCleanupOptions();
        loaded.RefreshPreview(persistedCleanup);

        bool hasRawSource = false;
        if (!string.IsNullOrWhiteSpace(manifest.RawSourceRelativePath))
        {
            string rawPath = ResolveProjectRelativePath(fullProjectDir, manifest.RawSourceRelativePath);
            if (File.Exists(rawPath))
            {
                loaded.LoadRawImage(rawPath);
                hasRawSource = true;
            }
        }

        // Restore persisted authoring settings after LoadRawImage (which computes initial heuristics).
        loaded.SplitBounds = manifest.SplitBounds ?? new PartSplitBounds();
        loaded.EnableAutoSplit = manifest.EnableAutoSplit;
        loaded.RigConfig = manifest.RigConfig ?? new CharacterRigConfig();
        loaded.FillEyeSocketsSclera = manifest.FillEyeSocketsSclera;
        loaded.ScleraColorHex = string.IsNullOrWhiteSpace(manifest.ScleraColorHex)
            ? CharacterPackExportRequest.DefaultScleraColorHex
            : manifest.ScleraColorHex;

        WalkProjectSettings persistedWalk = ReconcileWalkSettings(manifest.WalkSettings);
        loaded.WalkSettings = persistedWalk;

        int loadedParts = LoadPartOverrides(fullProjectDir, manifest.PartOverrides, loaded);

        bool hasWalkSource = false;
        if (!string.IsNullOrWhiteSpace(persistedWalk.SourceImageRelativePath))
        {
            string walkPath = ResolveProjectRelativePath(fullProjectDir, persistedWalk.SourceImageRelativePath);
            if (File.Exists(walkPath))
            {
                loaded.LoadWalkSourceImage(walkPath);
                hasWalkSource = true;
            }
        }

        loaded.WalkSettings = persistedWalk;
        TryLoadBakedWalkSheet(fullProjectDir, persistedWalk, loaded);
        loaded.MarkSaved(readTimeUtc);
        workspace.ReplaceWith(loaded);

        return new StudioProjectOpenResult
        {
            ProjectDirectory = fullProjectDir,
            Manifest = manifest,
            LoadedPartOverrideCount = loadedParts,
            HasRawSource = hasRawSource,
            HasWalkSource = hasWalkSource
        };
    }

    public string RecordRun(
        string projectDirectory,
        RunArtifactManifest run,
        int maxUnpinnedRuns = DefaultMaxUnpinnedRuns)
    {
        return _runHistory.RecordRun(projectDirectory, run, maxUnpinnedRuns);
    }

    public IReadOnlyList<RunArtifactManifest> ListRuns(string projectDirectory)
    {
        return _runHistory.ListRuns(projectDirectory);
    }

    public RunArtifactManifest? MarkLatestRunExported(string projectDirectory)
    {
        return _runHistory.MarkLatestRunExported(projectDirectory);
    }

    public int PruneRuns(string projectDirectory, int maxUnpinnedRuns = DefaultMaxUnpinnedRuns)
    {
        return _runHistory.PruneRuns(projectDirectory, maxUnpinnedRuns);
    }

    private static WalkProjectSettings ReconcileWalkSettings(WalkProjectSettings? raw)
    {
        if (raw is null)
        {
            return new WalkProjectSettings();
        }

        GaitProfile normalized = (raw.GaitProfile ?? GaitProfile.CreateDefault()).Normalized();
        return raw with
        {
            GaitProfile = normalized,
            GaitParameters = normalized.ToParameterDictionary()
        };
    }

    private static int LoadPartOverrides(
        string fullProjectDir,
        IReadOnlyList<StudioProjectPartOverrideRecord>? partRecords,
        StudioWorkspaceService workspace)
    {
        if (partRecords is null)
        {
            return 0;
        }

        int loadedParts = 0;
        foreach (StudioProjectPartOverrideRecord record in partRecords)
        {
            if (string.IsNullOrWhiteSpace(record.RelativePath))
            {
                continue;
            }

            string partPath = ResolveProjectRelativePath(fullProjectDir, record.RelativePath);
            if (File.Exists(partPath))
            {
                workspace.SetPartOverride(record.Kind, partPath, record.RequiresBackgroundRemoval);
                loadedParts++;
            }
        }

        return loadedParts;
    }

    private static void TryLoadBakedWalkSheet(
        string fullProjectDir,
        WalkProjectSettings walkSettings,
        StudioWorkspaceService workspace)
    {
        if (string.IsNullOrWhiteSpace(walkSettings.BakedWalkSheetRelativePath)
            || (walkSettings.BakedWalkSheetConfig is null))
        {
            return;
        }

        string bakedPath = ResolveProjectRelativePath(fullProjectDir, walkSettings.BakedWalkSheetRelativePath);
        if (!File.Exists(bakedPath))
        {
            return;
        }

        using FileStream stream = File.OpenRead(bakedPath);
        SKBitmap? decoded = SKBitmap.Decode(stream);
        if ((decoded is null) || (decoded.Width <= 0) || (decoded.Height <= 0))
        {
            decoded?.Dispose();
            return;
        }

        workspace.SetBakedWalkSheet(new WalkBakeResult(decoded, walkSettings.BakedWalkSheetConfig));
    }

    private static string? SaveOptionalBitmapAsPng(string fullProjectDir, SKBitmap? bitmap, string fileName)
    {
        if (bitmap is null)
        {
            return null;
        }

        string relativePath = Path.Combine(SourcesFolderName, fileName);
        string targetPath = Path.Combine(fullProjectDir, relativePath);
        AtomicFileWriter.WriteBitmapAsPng(bitmap, targetPath);
        return ToPortableRelativePath(relativePath);
    }

    private static List<StudioProjectPartOverrideRecord> SavePartOverrides(
        string fullProjectDir,
        string partsDir,
        StudioWorkspaceService workspace,
        StudioProjectManifest? existingManifest)
    {
        var records = new List<StudioProjectPartOverrideRecord>();
        IReadOnlyList<PartOverrideEntry> overrides = workspace.GetPartOverrides();

        foreach (PartOverrideEntry entry in overrides)
        {
            string partFileName = $"{entry.Kind}.png";
            string relativePath = Path.Combine(SourcesFolderName, PartOverridesFolderName, partFileName);
            string targetPath = Path.Combine(partsDir, partFileName);

            SKBitmap? bitmap = workspace.GetPartOverrideBitmap(entry.Kind);
            if (bitmap is not null)
            {
                AtomicFileWriter.WriteBitmapAsPng(bitmap, targetPath);
            }
            else if (File.Exists(entry.SourceFilePath))
            {
                CopyOrEncodeAsPng(entry.SourceFilePath, targetPath);
            }

            string originalFileName = ResolveOriginalPartFileName(
                fullProjectDir,
                entry,
                existingManifest);

            records.Add(new StudioProjectPartOverrideRecord
            {
                Kind = entry.Kind,
                RelativePath = ToPortableRelativePath(relativePath),
                OriginalFileName = originalFileName,
                RequiresBackgroundRemoval = entry.RequiresBackgroundRemoval
            });
        }

        return records;
    }

    private static string? ResolveOriginalRawFileName(
        string fullProjectDir,
        string? rawSourcePath,
        string? existingOriginalFileName)
    {
        if (string.IsNullOrWhiteSpace(rawSourcePath))
        {
            return existingOriginalFileName;
        }

        if (IsInsideProjectSources(fullProjectDir, rawSourcePath) && !string.IsNullOrWhiteSpace(existingOriginalFileName))
        {
            return existingOriginalFileName;
        }

        return Path.GetFileName(rawSourcePath);
    }

    private static string ResolveOriginalPartFileName(
        string fullProjectDir,
        PartOverrideEntry entry,
        StudioProjectManifest? existingManifest)
    {
        if (IsInsideProjectSources(fullProjectDir, entry.SourceFilePath) && (existingManifest?.PartOverrides is not null))
        {
            foreach (StudioProjectPartOverrideRecord previous in existingManifest.PartOverrides)
            {
                if ((previous.Kind == entry.Kind) && !string.IsNullOrWhiteSpace(previous.OriginalFileName))
                {
                    return previous.OriginalFileName;
                }
            }
        }

        return string.IsNullOrWhiteSpace(entry.SourceFilePath)
            ? entry.FileName
            : Path.GetFileName(entry.SourceFilePath);
    }

    private static bool IsInsideProjectSources(string fullProjectDir, string candidatePath)
    {
        if (string.IsNullOrWhiteSpace(candidatePath))
        {
            return false;
        }

        string sourcesDir = NormalizeDirectoryPath(Path.Combine(fullProjectDir, SourcesFolderName));
        string normalizedCandidate = Path.GetFullPath(candidatePath);
        return normalizedCandidate.StartsWith(sourcesDir, StringComparison.OrdinalIgnoreCase);
    }

    private static void CopyOrEncodeAsPng(string sourcePath, string targetPath)
    {
        string fullSource = Path.GetFullPath(sourcePath);
        string fullTarget = Path.GetFullPath(targetPath);
        if (string.Equals(fullSource, fullTarget, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        using FileStream stream = File.OpenRead(fullSource);
        using SKBitmap? decoded = SKBitmap.Decode(stream);
        if (decoded is null)
        {
            throw new InvalidDataException($"Unable to decode part override image: {fullSource}");
        }

        AtomicFileWriter.WriteBitmapAsPng(decoded, fullTarget);
    }

    private static StudioProjectManifest? TryReadManifest(string fullProjectDir)
    {
        string manifestPath = Path.Combine(fullProjectDir, StudioProjectManifest.ManifestFileName);
        if (!File.Exists(manifestPath))
        {
            return null;
        }

        try
        {
            string json = File.ReadAllText(manifestPath);
            return JsonSerializer.Deserialize<StudioProjectManifest>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string ResolveProjectRelativePath(string fullProjectDir, string relativePath)
    {
        string combined = Path.GetFullPath(Path.Combine(fullProjectDir, relativePath));
        string normalizedRoot = NormalizeDirectoryPath(fullProjectDir);
        string normalizedTarget = Path.GetFullPath(combined);

        if (!normalizedTarget.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Relative path escapes project directory: {relativePath}");
        }

        return normalizedTarget;
    }

    private static string NormalizeDirectoryPath(string path)
    {
        string full = Path.GetFullPath(path)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return full + Path.DirectorySeparatorChar;
    }

    private static bool IsSameOrSubdirectory(string candidate, string root)
    {
        return candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    private static string ToPortableRelativePath(string relativePath)
    {
        return relativePath.Replace('\\', '/');
    }
}
