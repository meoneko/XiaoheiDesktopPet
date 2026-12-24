using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using XiaoheiDesktopPet.Contracts;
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
    private readonly SplitRigDiagnosticsService _diagnosticsService;
    private readonly DiagnosticOverlayRenderer _diagnosticOverlayRenderer;
    private readonly AtomicPackExporter _exporter;
    private readonly StudioProjectService _projectService;
    private readonly PreviewArtifactService _previewService;
    private readonly WalkBakeCommandHandler _walkBakeHandler;
    private readonly Func<DateTimeOffset> _utcNowProvider;
    private bool _disposed;

    public StudioHostDispatcher(Func<DateTimeOffset>? utcNowProvider = null)
    {
        _utcNowProvider = utcNowProvider ?? (() => DateTimeOffset.UtcNow);
        _cleanupService = new ImageCleanupService();
        _partSplitter = new PartSplitterService();
        _diagnosticsService = new SplitRigDiagnosticsService(_partSplitter);
        _diagnosticOverlayRenderer = new DiagnosticOverlayRenderer();
        _exporter = new AtomicPackExporter(_cleanupService, _partSplitter);
        _projectService = new StudioProjectService(_utcNowProvider);
        _previewService = new PreviewArtifactService(
            new LivePreviewAssetBuilder(_partSplitter),
            new LivePreviewRenderer(),
            new AnimatedGifEncoder(),
            _projectService,
            _utcNowProvider);
        _walkBakeHandler = new WalkBakeCommandHandler(
            new WalkCycleBakerService(_cleanupService),
            new WalkQualityMetricsService(),
            _diagnosticOverlayRenderer,
            _projectService);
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
                    "cleanup_split" or "cleanup-split" => HandleCleanupSplit(args),
                    "rig" => HandleRig(args),
                    "walk_bake" or "walk-bake" => HandleWalkBake(args),
                    "preview" => HandlePreview(args),
                    "export" => HandleExport(args),
                    _ => Fail(
                        $"Unknown command '{request.Command}'. "
                        + "Supported: project, cleanup_split, rig, walk_bake, preview, export.")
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

        var session = RegisterWarmSession(
            normalizedPath,
            workspace,
            manifest.CharacterId,
            manifest.DisplayName,
            manifest.BadgeColorHex);

        string? calibrationGridPath = SaveCalibrationGridIfAvailable(session);
        return Ok(BuildProjectSummary(session, manifest, wasWarm: false, calibrationGridPath));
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
        WarmProjectSession session = RegisterWarmSession(
            normalizedPath,
            workspace,
            openResult.Manifest.CharacterId,
            openResult.Manifest.DisplayName,
            openResult.Manifest.BadgeColorHex);

        return Ok(BuildProjectSummary(session, openResult.Manifest, wasWarm: false));
    }

    private HostCommandResponse GetProjectStatus(string normalizedPath)
    {
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out bool wasWarm);
        return Ok(BuildProjectSummary(session, null, wasWarm));
    }

    private HostCommandResponse ImportRaw(string normalizedPath, JsonElement args)
    {
        string imagePath = GetString(args, "imagePath") ?? RequireString(args, "rawImagePath");
        return ImportAndSave(normalizedPath, workspace => workspace.LoadRawImage(imagePath));
    }

    private HostCommandResponse ImportWalk(string normalizedPath, JsonElement args)
    {
        string imagePath = RequireString(args, "imagePath");
        return ImportAndSave(normalizedPath, workspace => workspace.LoadWalkSourceImage(imagePath));
    }

    private HostCommandResponse ImportPart(string normalizedPath, JsonElement args)
    {
        string partName = RequireString(args, "part");
        string imagePath = RequireString(args, "imagePath");
        bool requiresBackgroundRemoval = GetBool(args, "requiresBackgroundRemoval", true);

        if (!Enum.TryParse<CharacterPartKind>(partName, ignoreCase: true, out CharacterPartKind partKind))
        {
            return Fail($"Invalid CharacterPartKind '{partName}'.");
        }

        return ImportAndSave(
            normalizedPath,
            workspace => workspace.SetPartOverride(partKind, imagePath, requiresBackgroundRemoval));
    }

    private HostCommandResponse ImportAndSave(string normalizedPath, Action<StudioWorkspaceService> applyImport)
    {
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out _);
        applyImport(session.Workspace);
        StudioProjectManifest manifest = _projectService.SaveProject(
            normalizedPath,
            session.Workspace,
            session.CharacterId,
            session.DisplayName,
            session.BadgeColorHex);

        string? calibrationGridPath = SaveCalibrationGridIfAvailable(session);
        return Ok(BuildProjectSummary(session, manifest, wasWarm: true, calibrationGridPath));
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

    private HostCommandResponse HandleCleanupSplit(JsonElement args)
    {
        string projectPath = RequireString(args, "projectPath");
        string normalizedPath = Path.GetFullPath(projectPath);
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out bool wasWarm);

        ImageCleanupOptions currentCleanup = session.Workspace.CleanupOptions;
        var updatedCleanup = new ImageCleanupOptions
        {
            BackgroundColorTolerance = GetInt(args, "backgroundColorTolerance", currentCleanup.BackgroundColorTolerance),
            AntiHaloPasses = GetInt(args, "antiHaloPasses", currentCleanup.AntiHaloPasses),
            AntiHaloColorTolerance = GetInt(args, "antiHaloColorTolerance", currentCleanup.AntiHaloColorTolerance),
            AlphaCutoff = GetByte(args, "alphaCutoff", currentCleanup.AlphaCutoff),
            SkipBackgroundRemoval = GetBool(args, "skipBackgroundRemoval", currentCleanup.SkipBackgroundRemoval),
            CropToContentBounds = GetBool(args, "cropToContentBounds", currentCleanup.CropToContentBounds),
            CropPaddingPixels = GetInt(args, "cropPaddingPixels", currentCleanup.CropPaddingPixels),
            TargetMaxWidth = GetNullableInt(args, "targetMaxWidth", currentCleanup.TargetMaxWidth),
            TargetMaxHeight = GetNullableInt(args, "targetMaxHeight", currentCleanup.TargetMaxHeight)
        };

        session.Workspace.RefreshPreview(updatedCleanup);

        if (GetBool(args, "autoEstimate", false))
        {
            session.Workspace.EstimateAndApplyCalibration(applyToWorkspace: true);
        }

        PartSplitBounds currentSplit = session.Workspace.SplitBounds;
        var updatedSplit = new PartSplitBounds
        {
            EarBottomY = GetDouble(args, "earBottomY", currentSplit.EarBottomY),
            HeadBottomY = GetDouble(args, "headBottomY", currentSplit.HeadBottomY),
            LeftEarRightX = GetDouble(args, "leftEarRightX", currentSplit.LeftEarRightX),
            RightEarLeftX = GetDouble(args, "rightEarLeftX", currentSplit.RightEarLeftX),
            TailSplitX = GetDouble(args, "tailSplitX", currentSplit.TailSplitX),
            JointOverlapRatio = GetDouble(args, "jointOverlapRatio", currentSplit.JointOverlapRatio),
            JointFeatherRatio = GetDouble(args, "jointFeatherRatio", currentSplit.JointFeatherRatio)
        }.Normalized();

        session.Workspace.SplitBounds = updatedSplit;
        session.Workspace.EnableAutoSplit = GetBool(args, "enableAutoSplit", session.Workspace.EnableAutoSplit);

        _projectService.SaveProject(
            normalizedPath,
            session.Workspace,
            session.CharacterId,
            session.DisplayName,
            session.BadgeColorHex);

        SplitRigDiagnosticsResult diagnostics = new();
        string? diagnosticOverlayPath = null;
        if (session.Workspace.CleanedPreviewBitmap is not null)
        {
            diagnostics = _diagnosticsService.Analyze(
                session.Workspace.CleanedPreviewBitmap,
                updatedSplit,
                session.Workspace.RigConfig);
            diagnosticOverlayPath = SaveDiagnosticOverlay(
                normalizedPath,
                "cleanup-split-overlay.png",
                session.Workspace.CleanedPreviewBitmap,
                updatedSplit,
                session.Workspace.RigConfig,
                diagnostics);
        }

        string? calibrationGridPath = SaveCalibrationGridIfAvailable(session);
        bool includeImage = GetBool(args, "includeImage", false);

        return Ok(new
        {
            projectPath = normalizedPath,
            wasWarm,
            cleanupOptions = session.Workspace.CleanupOptions,
            splitBounds = session.Workspace.SplitBounds,
            enableAutoSplit = session.Workspace.EnableAutoSplit,
            seamGap = diagnostics.SeamGap,
            haloPixelCount = diagnostics.HaloPixelCount,
            diagnosticOverlayPath,
            calibrationGridPath
        }, includeImage ? diagnosticOverlayPath : null);
    }

    private HostCommandResponse HandleRig(JsonElement args)
    {
        string projectPath = RequireString(args, "projectPath");
        string normalizedPath = Path.GetFullPath(projectPath);
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out bool wasWarm);

        CharacterRigConfig cur = session.Workspace.RigConfig;
        session.Workspace.RigConfig = new CharacterRigConfig
        {
            MainCenterX = GetDouble(args, "mainCenterX", cur.MainCenterX),
            NeckPivotX = GetDouble(args, "neckPivotX", cur.NeckPivotX),
            NeckPivotY = GetDouble(args, "neckPivotY", cur.NeckPivotY),
            TailPivotX = GetDouble(args, "tailPivotX", cur.TailPivotX),
            TailPivotY = GetDouble(args, "tailPivotY", cur.TailPivotY),
            EarLeftPivotX = GetDouble(args, "earLeftPivotX", cur.EarLeftPivotX),
            EarLeftPivotY = GetDouble(args, "earLeftPivotY", cur.EarLeftPivotY),
            EarRightPivotX = GetDouble(args, "earRightPivotX", cur.EarRightPivotX),
            EarRightPivotY = GetDouble(args, "earRightPivotY", cur.EarRightPivotY),
            MainLeftEyeX = GetDouble(args, "mainLeftEyeX", cur.MainLeftEyeX),
            MainLeftEyeY = GetDouble(args, "mainLeftEyeY", cur.MainLeftEyeY),
            MainRightEyeX = GetDouble(args, "mainRightEyeX", cur.MainRightEyeX),
            MainRightEyeY = GetDouble(args, "mainRightEyeY", cur.MainRightEyeY),
            MainEyeRx = GetDouble(args, "mainEyeRx", cur.MainEyeRx),
            MainEyeRy = GetDouble(args, "mainEyeRy", cur.MainEyeRy),
            MiniCenterX = GetDouble(args, "miniCenterX", cur.MiniCenterX),
            MiniLeftEyeX = GetDouble(args, "miniLeftEyeX", cur.MiniLeftEyeX),
            MiniLeftEyeY = GetDouble(args, "miniLeftEyeY", cur.MiniLeftEyeY),
            MiniRightEyeX = GetDouble(args, "miniRightEyeX", cur.MiniRightEyeX),
            MiniRightEyeY = GetDouble(args, "miniRightEyeY", cur.MiniRightEyeY),
            MiniEyeRx = GetDouble(args, "miniEyeRx", cur.MiniEyeRx),
            MiniEyeRy = GetDouble(args, "miniEyeRy", cur.MiniEyeRy),
            EyelidColorHex = GetString(args, "eyelidColorHex") ?? cur.EyelidColorHex,
            IrisColorHex = GetString(args, "irisColorHex") ?? cur.IrisColorHex,
            PupilColorHex = GetString(args, "pupilColorHex") ?? cur.PupilColorHex,
            BlushColorHex = GetString(args, "blushColorHex") ?? cur.BlushColorHex
        };

        session.Workspace.FillEyeSocketsSclera = GetBool(
            args,
            "fillEyeSocketsSclera",
            session.Workspace.FillEyeSocketsSclera);
        string? scleraHex = GetString(args, "scleraColorHex");
        if (!string.IsNullOrWhiteSpace(scleraHex))
        {
            session.Workspace.ScleraColorHex = scleraHex;
        }

        bool requiresBgRemoval = GetBool(args, "requiresBackgroundRemoval", true);
        TryImportPoseOverride(args, "mainSleepImagePath", CharacterPartKind.MainSleep, session, requiresBgRemoval);
        TryImportPoseOverride(args, "mainFlyImagePath", CharacterPartKind.MainFly, session, requiresBgRemoval);
        TryImportPoseOverride(args, "miniBaseImagePath", CharacterPartKind.MiniRigBase, session, requiresBgRemoval);
        TryImportPoseOverride(args, "miniSleepImagePath", CharacterPartKind.MiniSleep, session, requiresBgRemoval);
        TryImportPoseOverride(args, "miniFlyImagePath", CharacterPartKind.MiniFly, session, requiresBgRemoval);
        TryImportPoseOverride(args, "miniHappyImagePath", CharacterPartKind.MiniHappy, session, requiresBgRemoval);

        _projectService.SaveProject(
            normalizedPath,
            session.Workspace,
            session.CharacterId,
            session.DisplayName,
            session.BadgeColorHex);

        SplitRigDiagnosticsResult diagnostics = new();
        string? diagnosticOverlayPath = null;
        if (session.Workspace.CleanedPreviewBitmap is not null)
        {
            diagnostics = _diagnosticsService.Analyze(
                session.Workspace.CleanedPreviewBitmap,
                session.Workspace.SplitBounds,
                session.Workspace.RigConfig);
            diagnosticOverlayPath = SaveDiagnosticOverlay(
                normalizedPath,
                "rig-overlay.png",
                session.Workspace.CleanedPreviewBitmap,
                session.Workspace.SplitBounds,
                session.Workspace.RigConfig,
                diagnostics);
        }

        bool includeImage = GetBool(args, "includeImage", false);
        return Ok(new
        {
            projectPath = normalizedPath,
            wasWarm,
            rigConfig = session.Workspace.RigConfig,
            fillEyeSocketsSclera = session.Workspace.FillEyeSocketsSclera,
            scleraColorHex = session.Workspace.ScleraColorHex,
            seamGap = diagnostics.SeamGap,
            haloPixelCount = diagnostics.HaloPixelCount,
            diagnosticOverlayPath,
            partOverrideCount = session.Workspace.GetPartOverrides().Count
        }, includeImage ? diagnosticOverlayPath : null);
    }

    private static void TryImportPoseOverride(
        JsonElement args,
        string argName,
        CharacterPartKind kind,
        WarmProjectSession session,
        bool requiresBackgroundRemoval)
    {
        string? path = GetString(args, argName);
        if (!string.IsNullOrWhiteSpace(path))
        {
            session.Workspace.SetPartOverride(kind, path, requiresBackgroundRemoval);
        }
    }

    private string? SaveCalibrationGridIfAvailable(WarmProjectSession session)
    {
        using SkiaSharp.SKBitmap? grid = session.Workspace.RenderCalibrationGrid(includeEstimate: true);
        if (grid is null)
        {
            return null;
        }

        string sourcesDir = Path.Combine(session.ProjectDirectory, "sources");
        Directory.CreateDirectory(sourcesDir);
        string outputPath = Path.Combine(sourcesDir, "calibration-grid.png");
        WritePng(grid, outputPath);
        return outputPath;
    }

    private string SaveDiagnosticOverlay(
        string projectDirectory,
        string fileName,
        SkiaSharp.SKBitmap cleanedCharacter,
        PartSplitBounds splitBounds,
        XiaoheiDesktopPet.Contracts.CharacterRigConfig rigConfig,
        SplitRigDiagnosticsResult diagnostics)
    {
        string diagnosticsDir = Path.Combine(projectDirectory, "diagnostics");
        Directory.CreateDirectory(diagnosticsDir);
        string outputPath = Path.Combine(diagnosticsDir, fileName);

        using SkiaSharp.SKBitmap overlay = _diagnosticOverlayRenderer.Render(
            cleanedCharacter,
            splitBounds,
            rigConfig,
            diagnostics);
        WritePng(overlay, outputPath);
        return outputPath;
    }

    private static void WritePng(SkiaSharp.SKBitmap bitmap, string path)
    {
        using SkiaSharp.SKImage image = SkiaSharp.SKImage.FromBitmap(bitmap);
        using SkiaSharp.SKData data = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        using FileStream stream = File.Create(path);
        data.SaveTo(stream);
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

    private HostCommandResponse HandleWalkBake(JsonElement args)
    {
        string projectPath = RequireString(args, "projectPath");
        string normalizedPath = Path.GetFullPath(projectPath);
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out bool wasWarm);
        return _walkBakeHandler.Execute(session, normalizedPath, wasWarm, args);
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
        return RegisterWarmSession(
            normalizedPath,
            workspace,
            openResult.Manifest.CharacterId,
            openResult.Manifest.DisplayName,
            openResult.Manifest.BadgeColorHex);
    }

    private WarmProjectSession RegisterWarmSession(
        string normalizedPath,
        StudioWorkspaceService workspace,
        string characterId,
        string displayName,
        string? badgeColorHex)
    {
        var session = new WarmProjectSession(
            normalizedPath,
            workspace,
            characterId,
            displayName,
            badgeColorHex,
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

    private object BuildProjectSummary(
        WarmProjectSession session,
        StudioProjectManifest? manifest,
        bool wasWarm,
        string? calibrationGridPath = null)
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
            calibrationGridPath,
            initialGuesses = session.Workspace.LastCalibrationEstimate,
            splitBounds = session.Workspace.SplitBounds,
            rigConfig = session.Workspace.RigConfig,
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

    private static int? GetNullableInt(JsonElement args, string propertyName, int? defaultValue)
    {
        if ((args.ValueKind != JsonValueKind.Object)
            || !args.TryGetProperty(propertyName, out JsonElement prop))
        {
            return defaultValue;
        }

        if (prop.ValueKind == JsonValueKind.Null)
        {
            return null;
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

    private static double GetDouble(JsonElement args, string propertyName, double defaultValue)
    {
        if ((args.ValueKind != JsonValueKind.Object)
            || !args.TryGetProperty(propertyName, out JsonElement prop))
        {
            return defaultValue;
        }

        if ((prop.ValueKind == JsonValueKind.Number) && prop.TryGetDouble(out double val))
        {
            return val;
        }

        if ((prop.ValueKind == JsonValueKind.String)
            && double.TryParse(
                prop.GetString(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double parsed))
        {
            return parsed;
        }

        return defaultValue;
    }

    private static byte GetByte(JsonElement args, string propertyName, byte defaultValue)
    {
        int value = GetInt(args, propertyName, defaultValue);
        return (byte)Math.Clamp(value, 0, 255);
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
