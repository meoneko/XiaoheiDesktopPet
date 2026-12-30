using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Manages persisted <c>runs</c> manifests inside a Studio Project, including retention pruning
/// and export-milestone protection (<see cref="RunArtifactManifest.IsExported"/>).
/// </summary>
public sealed class StudioRunHistoryStore
{
    public const int DefaultMaxUnpinnedRuns = 20;
    public const string RunsFolderName = "runs";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly Func<DateTimeOffset> _utcNowProvider;

    public StudioRunHistoryStore(Func<DateTimeOffset>? utcNowProvider = null)
    {
        _utcNowProvider = utcNowProvider ?? (() => DateTimeOffset.UtcNow);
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

        if ((run.RunId is "." or "..") || (Path.GetFileName(run.RunId) != run.RunId))
        {
            throw new ArgumentException("RunId must be a plain folder name.", nameof(run));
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
        AtomicFileWriter.WriteJson(runManifestPath, persistedRun, JsonOptions);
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
                    // The folder names the run: the text inside may be edited, and pruning deletes by this name.
                    runs.Add(item with { RunId = Path.GetFileName(runDir) });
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

    public RunArtifactManifest? MarkLatestRunExported(string projectDirectory)
    {
        string fullProjectDir = Path.GetFullPath(projectDirectory);
        IReadOnlyList<RunArtifactManifest> runs = ListRuns(fullProjectDir);
        if (runs.Count == 0)
        {
            return null;
        }

        RunArtifactManifest latest = runs[0];
        if (latest.IsExported)
        {
            return latest;
        }

        var updated = new RunArtifactManifest
        {
            RunId = latest.RunId,
            CreatedUtc = latest.CreatedUtc,
            Kind = latest.Kind,
            Label = latest.Label,
            IsPinned = latest.IsPinned,
            IsExported = true,
            ContactSheetRelativePath = latest.ContactSheetRelativePath,
            DiagnosticOverlayRelativePath = latest.DiagnosticOverlayRelativePath,
            AnimatedPreviewRelativePath = latest.AnimatedPreviewRelativePath,
            MetricsRelativePath = latest.MetricsRelativePath
        };

        string runManifestPath = Path.Combine(
            fullProjectDir,
            RunsFolderName,
            latest.RunId,
            RunArtifactManifest.FileName);
        AtomicFileWriter.WriteJson(runManifestPath, updated, JsonOptions);
        return updated;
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
}
