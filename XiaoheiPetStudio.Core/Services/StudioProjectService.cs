using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Persists and loads self-contained Studio Project directories (manifest, raw source artwork,
/// part overrides, and rolling <c>runs</c> artifacts) separately from runtime Character Packs.
/// </summary>
public sealed class StudioProjectService
{
    public const int DefaultMaxUnpinnedRuns = 20;
    public const string DefaultProjectsFolderName = "StudioProjects";
    public const string SourcesFolderName = "sources";
    public const string PartOverridesFolderName = "parts";
    public const string RunsFolderName = "runs";
    public const string RawSourceFileName = "raw-source.png";
    public const string WalkSourceFileName = "walk-source.png";

    private const int MaxDirectorySearchDepth = 6;
    private const int PngQuality = 100;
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

    public StudioProjectService(Func<DateTimeOffset>? utcNowProvider = null)
    {
        _utcNowProvider = utcNowProvider ?? (() => DateTimeOffset.UtcNow);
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
                    $"Studio Project directory '{projectDirectory}' must reside outside the runtime characters root '{charactersRootDirectory}'.");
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
        List<StudioProjectPartOverrideRecord> partRecords = SavePartOverrides(
            fullProjectDir,
            partsDir,
            workspace,
            existingManifest);

        WalkProjectSettings persistedWalkSettings = workspace.WalkSettings
            .WithSourceImageRelativePath(walkRelativePath);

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
        WriteJsonAtomically(manifestPath, manifest);
        return manifest;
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

        string json = File.ReadAllText(manifestPath);
        StudioProjectManifest manifest = JsonSerializer.Deserialize<StudioProjectManifest>(json, JsonOptions)
            ?? throw new InvalidDataException($"Unable to parse Studio project manifest: {manifestPath}");

        workspace.ClearRawSource();
        workspace.ClearPartOverrides();
        workspace.ClearWalkSource();
        workspace.ClearBakedWalkSheet();

        bool hasRawSource = false;
        if (!string.IsNullOrWhiteSpace(manifest.RawSourceRelativePath))
        {
            string rawPath = ResolveProjectRelativePath(fullProjectDir, manifest.RawSourceRelativePath);
            if (File.Exists(rawPath))
            {
                workspace.LoadRawImage(rawPath);
                hasRawSource = true;
            }
        }

        workspace.RefreshPreview(manifest.CleanupOptions ?? new ImageCleanupOptions());

        // Restore persisted authoring settings after LoadRawImage (which computes initial heuristics).
        workspace.SplitBounds = manifest.SplitBounds ?? new PartSplitBounds();
        workspace.EnableAutoSplit = manifest.EnableAutoSplit;
        workspace.RigConfig = manifest.RigConfig ?? new XiaoheiDesktopPet.Contracts.CharacterRigConfig();
        workspace.FillEyeSocketsSclera = manifest.FillEyeSocketsSclera;
        workspace.ScleraColorHex = string.IsNullOrWhiteSpace(manifest.ScleraColorHex)
            ? CharacterPackExportRequest.DefaultScleraColorHex
            : manifest.ScleraColorHex;
        workspace.WalkSettings = manifest.WalkSettings ?? new WalkProjectSettings();

        int loadedParts = 0;
        if (manifest.PartOverrides is not null)
        {
            foreach (StudioProjectPartOverrideRecord record in manifest.PartOverrides)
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
        }

        bool hasWalkSource = false;
        if (!string.IsNullOrWhiteSpace(workspace.WalkSettings.SourceImageRelativePath))
        {
            string walkPath = ResolveProjectRelativePath(
                fullProjectDir,
                workspace.WalkSettings.SourceImageRelativePath);
            if (File.Exists(walkPath))
            {
                workspace.LoadWalkSourceImage(walkPath);
                hasWalkSource = true;
            }
        }

        workspace.WalkSettings = manifest.WalkSettings ?? new WalkProjectSettings();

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
        ArgumentNullException.ThrowIfNull(run);

        if (string.IsNullOrWhiteSpace(run.RunId))
        {
            throw new ArgumentException("RunId cannot be empty.", nameof(run));
        }

        string fullProjectDir = Path.GetFullPath(projectDirectory);
        string runsDir = Path.Combine(fullProjectDir, RunsFolderName);
        string runDir = Path.Combine(runsDir, run.RunId);
        Directory.CreateDirectory(runDir);

        var persistedRun = new RunArtifactManifest
        {
            RunId = run.RunId,
            CreatedUtc = run.CreatedUtc == default ? _utcNowProvider() : run.CreatedUtc,
            Kind = string.IsNullOrWhiteSpace(run.Kind) ? RunArtifactManifest.DefaultKind : run.Kind,
            Label = run.Label,
            IsPinned = run.IsPinned,
            IsExported = run.IsExported,
            ContactSheetRelativePath = run.ContactSheetRelativePath,
            DiagnosticOverlayRelativePath = run.DiagnosticOverlayRelativePath,
            AnimatedPreviewRelativePath = run.AnimatedPreviewRelativePath,
            MetricsRelativePath = run.MetricsRelativePath
        };

        string runManifestPath = Path.Combine(runDir, RunArtifactManifest.FileName);
        WriteJsonAtomically(runManifestPath, persistedRun);
        PruneRuns(fullProjectDir, maxUnpinnedRuns);
        return runDir;
    }

    public IReadOnlyList<RunArtifactManifest> ListRuns(string projectDirectory)
    {
        string fullProjectDir = Path.GetFullPath(projectDirectory);
        string runsDir = Path.Combine(fullProjectDir, RunsFolderName);
        if (!Directory.Exists(runsDir))
        {
            return Array.Empty<RunArtifactManifest>();
        }

        var runs = new List<RunArtifactManifest>();
        foreach (string runDir in Directory.GetDirectories(runsDir))
        {
            string runManifestPath = Path.Combine(runDir, RunArtifactManifest.FileName);
            if (!File.Exists(runManifestPath))
            {
                continue;
            }

            try
            {
                string json = File.ReadAllText(runManifestPath);
                RunArtifactManifest? item = JsonSerializer.Deserialize<RunArtifactManifest>(json, JsonOptions);
                if (item is not null)
                {
                    runs.Add(item);
                }
            }
            catch (JsonException)
            {
                // Ignore corrupted run metadata entries rather than blocking project access.
            }
        }

        runs.Sort((a, b) =>
        {
            int byTime = b.CreatedUtc.CompareTo(a.CreatedUtc);
            return byTime != 0 ? byTime : string.CompareOrdinal(b.RunId, a.RunId);
        });

        return runs;
    }

    public int PruneRuns(string projectDirectory, int maxUnpinnedRuns = DefaultMaxUnpinnedRuns)
    {
        if (maxUnpinnedRuns < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxUnpinnedRuns));
        }

        string fullProjectDir = Path.GetFullPath(projectDirectory);
        string runsDir = Path.Combine(fullProjectDir, RunsFolderName);
        if (!Directory.Exists(runsDir))
        {
            return 0;
        }

        IReadOnlyList<RunArtifactManifest> allRuns = ListRuns(fullProjectDir);
        int unpinnedSeen = 0;
        int deletedCount = 0;

        foreach (RunArtifactManifest run in allRuns)
        {
            if (run.IsPinned || run.IsExported)
            {
                continue;
            }

            unpinnedSeen++;
            if (unpinnedSeen <= maxUnpinnedRuns)
            {
                continue;
            }

            string runDir = Path.Combine(runsDir, run.RunId);
            if (Directory.Exists(runDir))
            {
                Directory.Delete(runDir, recursive: true);
                deletedCount++;
            }
        }

        return deletedCount;
    }

    private static string? SaveOptionalBitmapAsPng(string fullProjectDir, SKBitmap? bitmap, string fileName)
    {
        if (bitmap is null)
        {
            return null;
        }

        string relativePath = Path.Combine(SourcesFolderName, fileName);
        string targetPath = Path.Combine(fullProjectDir, relativePath);
        SaveBitmapAsPngAtomically(bitmap, targetPath);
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
                SaveBitmapAsPngAtomically(bitmap, targetPath);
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

        SaveBitmapAsPngAtomically(decoded, fullTarget);
    }

    private static void SaveBitmapAsPngAtomically(SKBitmap bitmap, string targetPath)
    {
        WriteFileAtomically(targetPath, tempPath =>
        {
            using SKImage image = SKImage.FromBitmap(bitmap);
            using SKData data = image.Encode(SKEncodedImageFormat.Png, PngQuality);
            using FileStream stream = File.Create(tempPath);
            data.SaveTo(stream);
        });
    }

    private static void WriteJsonAtomically<T>(string targetPath, T value)
    {
        WriteFileAtomically(targetPath, tempPath =>
        {
            string json = JsonSerializer.Serialize(value, JsonOptions);
            File.WriteAllText(tempPath, json);
        });
    }

    private static void WriteFileAtomically(string targetPath, Action<string> writeTempFile)
    {
        string? directory = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = targetPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            writeTempFile(tempPath);
            File.Move(tempPath, targetPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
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
