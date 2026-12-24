using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Stateful in-memory command dispatcher for Studio Host, keeping open Studio Projects warm
/// and serving 1-to-1 commands (<c>project</c>, <c>preview</c>, <c>export</c>) for CLI, Named Pipe, and MCP.
/// </summary>
public sealed class StudioHostDispatcher : IDisposable
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly object _sync = new();
    private readonly Dictionary<string, WarmProjectSession> _sessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly ImageCleanupService _cleanupService;
    private readonly PartSplitterService _partSplitter;
    private readonly AtomicPackExporter _exporter;
    private readonly StudioProjectService _projectService;
    private readonly PreviewArtifactService _previewService;
    private readonly Func<DateTimeOffset> _utcNowProvider;
    private bool _disposed;

    public StudioHostDispatcher(Func<DateTimeOffset>? utcNowProvider = null)
    {
        _utcNowProvider = utcNowProvider ?? (() => DateTimeOffset.UtcNow);
        _cleanupService = new ImageCleanupService();
        _partSplitter = new PartSplitterService();
        _exporter = new AtomicPackExporter(_cleanupService, _partSplitter);
        _projectService = new StudioProjectService(_utcNowProvider);
        _previewService = new PreviewArtifactService(
            new LivePreviewAssetBuilder(_partSplitter),
            new LivePreviewRenderer(),
            new AnimatedGifEncoder(),
            _projectService,
            _utcNowProvider);
    }

    public int WarmSessionCount
    {
        get
        {
            lock (_sync)
            {
                return _sessions.Count;
            }
        }
    }

    public HostCommandResponse Execute(HostCommandRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        lock (_sync)
        {
            if (_disposed)
            {
                return Fail("Studio Host dispatcher has been disposed.");
            }

            try
            {
                string command = (request.Command ?? string.Empty).Trim().ToLowerInvariant();
                JsonElement args = request.Arguments ?? default;

                return command switch
                {
                    "ping" => Ok(new { status = "ok", warmProjects = _sessions.Count }),
                    "project" => HandleProject(args),
                    "preview" => HandlePreview(args),
                    "export" => HandleExport(args),
                    _ => Fail($"Unknown command '{request.Command}'. Supported commands: project, preview, export.")
                };
            }
            catch (Exception ex)
            {
                return Fail(ex.Message);
            }
        }
    }

    private HostCommandResponse HandleProject(JsonElement args)
    {
        string action = GetString(args, "action")?.Trim().ToLowerInvariant() ?? "status";
        string projectPath = RequireString(args, "projectPath");
        string normalizedPath = Path.GetFullPath(projectPath);

        switch (action)
        {
            case "create":
                return CreateProject(normalizedPath, args);
            case "open":
                return OpenProject(normalizedPath, GetBool(args, "reload", false));
            case "status":
                return GetProjectStatus(normalizedPath);
            case "import-raw":
                return ImportRaw(normalizedPath, args);
            case "import-walk":
                return ImportWalk(normalizedPath, args);
            case "import-part":
                return ImportPart(normalizedPath, args);
            case "save":
                return SaveProject(normalizedPath, args);
            case "close":
                return CloseProject(normalizedPath);
            case "list-runs":
                return ListProjectRuns(normalizedPath);
            default:
                return Fail($"Unknown project action '{action}'.");
        }
    }

    private HostCommandResponse CreateProject(string normalizedPath, JsonElement args)
    {
        string? characterId = GetString(args, "characterId");
        if (string.IsNullOrWhiteSpace(characterId))
        {
            characterId = Path.GetFileName(normalizedPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        }

        string displayName = GetString(args, "displayName") ?? characterId;
        string? badgeColorHex = GetString(args, "badgeColorHex");
        string? rawImagePath = GetString(args, "rawImagePath");

        DisposeSessionIfPresent(normalizedPath);

        var workspace = new StudioWorkspaceService(_cleanupService, _exporter);
        if (!string.IsNullOrWhiteSpace(rawImagePath))
        {
            workspace.LoadRawImage(rawImagePath);
        }

        StudioProjectManifest manifest = _projectService.SaveProject(
            normalizedPath,
            workspace,
            characterId,
            displayName,
            badgeColorHex);

        var session = new WarmProjectSession(
            normalizedPath,
            workspace,
            manifest.CharacterId,
            manifest.DisplayName,
            manifest.BadgeColorHex,
            _utcNowProvider());
        _sessions[normalizedPath] = session;

        return Ok(BuildProjectSummary(session, manifest, wasWarm: false));
    }

    private HostCommandResponse OpenProject(string normalizedPath, bool reload)
    {
        if (!reload && _sessions.TryGetValue(normalizedPath, out WarmProjectSession? existing))
        {
            existing.LastAccessedUtc = _utcNowProvider();
            return Ok(BuildProjectSummary(existing, null, wasWarm: true));
        }

        DisposeSessionIfPresent(normalizedPath);

        var workspace = new StudioWorkspaceService(_cleanupService, _exporter);
        StudioProjectOpenResult openResult = _projectService.OpenProject(normalizedPath, workspace);
        var session = new WarmProjectSession(
            normalizedPath,
            workspace,
            openResult.Manifest.CharacterId,
            openResult.Manifest.DisplayName,
            openResult.Manifest.BadgeColorHex,
            _utcNowProvider());
        _sessions[normalizedPath] = session;

        return Ok(BuildProjectSummary(session, openResult.Manifest, wasWarm: false));
    }

    private HostCommandResponse GetProjectStatus(string normalizedPath)
    {
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out bool wasWarm);
        return Ok(BuildProjectSummary(session, null, wasWarm));
    }

    private HostCommandResponse ImportRaw(string normalizedPath, JsonElement args)
    {
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out _);
        string imagePath = RequireString(args, "imagePath");

        session.Workspace.LoadRawImage(imagePath);
        StudioProjectManifest manifest = _projectService.SaveProject(
            normalizedPath,
            session.Workspace,
            session.CharacterId,
            session.DisplayName,
            session.BadgeColorHex);

        return Ok(BuildProjectSummary(session, manifest, wasWarm: true));
    }

    private HostCommandResponse ImportWalk(string normalizedPath, JsonElement args)
    {
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out _);
        string imagePath = RequireString(args, "imagePath");

        session.Workspace.LoadWalkSourceImage(imagePath);
        StudioProjectManifest manifest = _projectService.SaveProject(
            normalizedPath,
            session.Workspace,
            session.CharacterId,
            session.DisplayName,
            session.BadgeColorHex);

        return Ok(BuildProjectSummary(session, manifest, wasWarm: true));
    }

    private HostCommandResponse ImportPart(string normalizedPath, JsonElement args)
    {
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out _);
        string partName = RequireString(args, "part");
        string imagePath = RequireString(args, "imagePath");
        bool requiresBackgroundRemoval = GetBool(args, "requiresBackgroundRemoval", true);

        if (!Enum.TryParse<CharacterPartKind>(partName, ignoreCase: true, out CharacterPartKind partKind))
        {
            return Fail($"Invalid CharacterPartKind '{partName}'.");
        }

        session.Workspace.SetPartOverride(partKind, imagePath, requiresBackgroundRemoval);
        StudioProjectManifest manifest = _projectService.SaveProject(
            normalizedPath,
            session.Workspace,
            session.CharacterId,
            session.DisplayName,
            session.BadgeColorHex);

        return Ok(BuildProjectSummary(session, manifest, wasWarm: true));
    }

    private HostCommandResponse SaveProject(string normalizedPath, JsonElement args)
    {
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out _);
        string characterId = GetString(args, "characterId") ?? session.CharacterId;
        string displayName = GetString(args, "displayName") ?? session.DisplayName;
        string? badgeColorHex = GetString(args, "badgeColorHex") ?? session.BadgeColorHex;

        session.CharacterId = characterId;
        session.DisplayName = displayName;
        session.BadgeColorHex = badgeColorHex;

        StudioProjectManifest manifest = _projectService.SaveProject(
            normalizedPath,
            session.Workspace,
            characterId,
            displayName,
            badgeColorHex);

        return Ok(BuildProjectSummary(session, manifest, wasWarm: true));
    }

    private HostCommandResponse CloseProject(string normalizedPath)
    {
        bool closed = DisposeSessionIfPresent(normalizedPath);
        return Ok(new
        {
            projectPath = normalizedPath,
            closed,
            warmProjects = _sessions.Count
        });
    }

    private HostCommandResponse ListProjectRuns(string normalizedPath)
    {
        IReadOnlyList<RunArtifactManifest> runs = _projectService.ListRuns(normalizedPath);
        return Ok(new
        {
            projectPath = normalizedPath,
            runCount = runs.Count,
            runs
        });
    }

    private HostCommandResponse HandlePreview(JsonElement args)
    {
        string projectPath = RequireString(args, "projectPath");
        string normalizedPath = Path.GetFullPath(projectPath);
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out bool wasWarm);

        PreviewAnimationState state = PreviewAnimationState.Idle;
        string? stateArg = GetString(args, "state");
        if (!string.IsNullOrWhiteSpace(stateArg)
            && !Enum.TryParse(stateArg, ignoreCase: true, out state))
        {
            return Fail($"Invalid preview state '{stateArg}'.");
        }

        int frameCount = GetInt(args, "frames", RunArtifactRequest.DefaultFrameCount);
        int fps = GetInt(args, "fps", RunArtifactRequest.DefaultFps);
        int width = GetInt(args, "width", RunArtifactRequest.DefaultFrameWidth);
        int height = GetInt(args, "height", RunArtifactRequest.DefaultFrameHeight);
        string? label = GetString(args, "label");
        bool pin = GetBool(args, "pin", false);
        bool includeImage = GetBool(args, "includeImage", false);

        var request = new RunArtifactRequest
        {
            State = state,
            FrameCount = frameCount,
            Fps = fps,
            FrameWidth = width,
            FrameHeight = height,
            Label = label,
            IsPinned = pin,
            Kind = "preview"
        };

        RunArtifactResult result = _previewService.GenerateRunArtifact(session.Workspace, request, normalizedPath);

        var payload = new
        {
            projectPath = normalizedPath,
            wasWarm,
            runId = result.RunId,
            runDirectory = result.RunDirectory,
            contactSheetPath = result.ContactSheetPath,
            animatedPreviewPath = result.AnimatedPreviewPath,
            metricsPath = result.MetricsPath,
            metrics = result.Metrics
        };

        return Ok(payload, includeImage ? result.ContactSheetPath : null);
    }

    private HostCommandResponse HandleExport(JsonElement args)
    {
        string projectPath = RequireString(args, "projectPath");
        string normalizedPath = Path.GetFullPath(projectPath);
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out bool wasWarm);

        string outputRoot = RequireString(args, "outputRoot");
        string characterId = GetString(args, "characterId") ?? session.CharacterId;
        string displayName = GetString(args, "displayName") ?? session.DisplayName;
        string? badgeColorHex = GetString(args, "badgeColorHex") ?? session.BadgeColorHex;

        CharacterPackExportResult exportResult = session.Workspace.ExportPack(
            characterId,
            displayName,
            outputRoot,
            badgeColorHex);

        return Ok(new
        {
            projectPath = normalizedPath,
            wasWarm,
            characterId = exportResult.AnimationConfig.CharacterId,
            displayName = exportResult.AnimationConfig.DisplayName,
            badgeColorHex = exportResult.AnimationConfig.BadgeColorHex,
            characterDirectory = exportResult.CharacterDirectory,
            exportedFiles = exportResult.ExportedFiles
        });
    }

    private WarmProjectSession EnsureWarmSession(string normalizedPath, out bool wasWarm)
    {
        if (_sessions.TryGetValue(normalizedPath, out WarmProjectSession? existing))
        {
            existing.LastAccessedUtc = _utcNowProvider();
            wasWarm = true;
            return existing;
        }

        wasWarm = false;
        var workspace = new StudioWorkspaceService(_cleanupService, _exporter);
        StudioProjectOpenResult openResult = _projectService.OpenProject(normalizedPath, workspace);
        var session = new WarmProjectSession(
            normalizedPath,
            workspace,
            openResult.Manifest.CharacterId,
            openResult.Manifest.DisplayName,
            openResult.Manifest.BadgeColorHex,
            _utcNowProvider());
        _sessions[normalizedPath] = session;
        return session;
    }

    private bool DisposeSessionIfPresent(string normalizedPath)
    {
        if (!_sessions.TryGetValue(normalizedPath, out WarmProjectSession? existing))
        {
            return false;
        }

        _sessions.Remove(normalizedPath);
        existing.Dispose();
        return true;
    }

    private object BuildProjectSummary(WarmProjectSession session, StudioProjectManifest? manifest, bool wasWarm)
    {
        int runCount = _projectService.ListRuns(session.ProjectDirectory).Count;
        return new
        {
            projectPath = session.ProjectDirectory,
            characterId = session.CharacterId,
            displayName = session.DisplayName,
            badgeColorHex = session.BadgeColorHex,
            wasWarm,
            hasRawSource = session.Workspace.RawSourceBitmap is not null,
            hasCleanedPreview = session.Workspace.CleanedPreviewBitmap is not null,
            cleanedWidth = session.Workspace.CleanedPreviewBitmap?.Width ?? 0,
            cleanedHeight = session.Workspace.CleanedPreviewBitmap?.Height ?? 0,
            hasWalkSource = session.Workspace.WalkSourceBitmap is not null,
            hasBakedWalkSheet = session.Workspace.BakedWalkSheet is not null,
            partOverrideCount = session.Workspace.GetPartOverrides().Count,
            runCount,
            updatedUtc = manifest?.UpdatedUtc
        };
    }

    private static HostCommandResponse Ok(object payload, string? inlineImagePath = null)
    {
        JsonElement element = JsonSerializer.SerializeToElement(payload, JsonOptions);
        return new HostCommandResponse
        {
            Success = true,
            Payload = element,
            InlineImagePath = inlineImagePath
        };
    }

    private static HostCommandResponse Fail(string error)
    {
        return new HostCommandResponse
        {
            Success = false,
            Error = error
        };
    }

    private static string RequireString(JsonElement args, string propertyName)
    {
        string? value = GetString(args, propertyName);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"Missing required argument '{propertyName}'.");
        }

        return value;
    }

    private static string? GetString(JsonElement args, string propertyName)
    {
        if ((args.ValueKind != JsonValueKind.Object)
            || !args.TryGetProperty(propertyName, out JsonElement prop))
        {
            return null;
        }

        return prop.ValueKind == JsonValueKind.String ? prop.GetString() : prop.ToString();
    }

    private static int GetInt(JsonElement args, string propertyName, int defaultValue)
    {
        if ((args.ValueKind != JsonValueKind.Object)
            || !args.TryGetProperty(propertyName, out JsonElement prop))
        {
            return defaultValue;
        }

        if ((prop.ValueKind == JsonValueKind.Number) && prop.TryGetInt32(out int intVal))
        {
            return intVal;
        }

        if ((prop.ValueKind == JsonValueKind.String) && int.TryParse(prop.GetString(), out int parsed))
        {
            return parsed;
        }

        return defaultValue;
    }

    private static bool GetBool(JsonElement args, string propertyName, bool defaultValue)
    {
        if ((args.ValueKind != JsonValueKind.Object)
            || !args.TryGetProperty(propertyName, out JsonElement prop))
        {
            return defaultValue;
        }

        if (prop.ValueKind == JsonValueKind.True)
        {
            return true;
        }

        if (prop.ValueKind == JsonValueKind.False)
        {
            return false;
        }

        if ((prop.ValueKind == JsonValueKind.String) && bool.TryParse(prop.GetString(), out bool parsed))
        {
            return parsed;
        }

        return defaultValue;
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            foreach (WarmProjectSession session in _sessions.Values)
            {
                session.Dispose();
            }

            _sessions.Clear();
        }
    }
}
