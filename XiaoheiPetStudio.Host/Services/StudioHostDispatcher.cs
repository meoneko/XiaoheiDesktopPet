using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using SkiaSharp;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Stateful in-memory command dispatcher for Studio Host, keeping open Studio Projects warm
/// and serving 1-to-1 commands (<c>project</c>, <c>cleanup_split</c>, <c>rig</c>, <c>walk_bake</c>,
/// <c>preview</c>, <c>export</c>) for CLI, Named Pipe, and MCP.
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
    private readonly WarmSessionRegistry _registry;
    private readonly ImageCleanupService _cleanupService;
    private readonly PartSplitterService _partSplitter;
    private readonly DiagnosticOverlayRenderer _diagnosticOverlayRenderer;
    private readonly AtomicPackExporter _exporter;
    private readonly StudioProjectService _projectService;
    private readonly PreviewArtifactService _previewService;
    private readonly SplitRigDiagnosticsService _splitRigDiagnostics;
    private readonly RigAndSplitCommandHandler _rigAndSplitHandler;
    private readonly WalkCycleBakerService _walkBaker;
    private readonly WalkQualityMetricsService _walkMetrics;
    private readonly WalkObjectiveEvaluator _walkEvaluator;
    private readonly WalkOptimizerService _walkOptimizer;
    private readonly WalkOptimizationArtifactService _walkOptimizationArtifacts;
    private readonly WalkBakeCommandHandler _walkBakeHandler;
    private readonly WalkOptimizeCommandHandler _walkOptimizeHandler;
    private readonly RoslynCodeModeService _codeModeService;
    private readonly Func<DateTimeOffset> _utcNowProvider;
    private bool _disposed;

    public StudioHostDispatcher(Func<DateTimeOffset>? utcNowProvider = null)
    {
        _utcNowProvider = utcNowProvider ?? (() => DateTimeOffset.UtcNow);
        _cleanupService = new ImageCleanupService();
        _partSplitter = new PartSplitterService();
        _diagnosticOverlayRenderer = new DiagnosticOverlayRenderer();
        _exporter = new AtomicPackExporter(_cleanupService, _partSplitter);
        _projectService = new StudioProjectService(_utcNowProvider);
        _registry = new WarmSessionRegistry(_cleanupService, _exporter, _projectService, _utcNowProvider);
        _previewService = new PreviewArtifactService(
            new LivePreviewAssetBuilder(_partSplitter),
            new LivePreviewRenderer(),
            new AnimatedGifEncoder(),
            _projectService,
            _utcNowProvider,
            _diagnosticOverlayRenderer);
        _splitRigDiagnostics = new SplitRigDiagnosticsService(_partSplitter);
        _rigAndSplitHandler = new RigAndSplitCommandHandler(
            _splitRigDiagnostics,
            _diagnosticOverlayRenderer,
            _projectService);
        _walkBaker = new WalkCycleBakerService(_cleanupService);
        _walkMetrics = new WalkQualityMetricsService();
        _walkEvaluator = new WalkObjectiveEvaluator();
        _walkOptimizer = new WalkOptimizerService(_walkBaker, _walkMetrics, _walkEvaluator);
        _walkOptimizationArtifacts = new WalkOptimizationArtifactService(
            _walkBaker,
            _diagnosticOverlayRenderer,
            new AnimatedGifEncoder(),
            _projectService,
            _utcNowProvider);
        _walkBakeHandler = new WalkBakeCommandHandler(
            _walkBaker,
            _walkMetrics,
            _diagnosticOverlayRenderer,
            _projectService);
        _walkOptimizeHandler = new WalkOptimizeCommandHandler(
            _walkOptimizer,
            _walkOptimizationArtifacts,
            _projectService);
        _codeModeService = new RoslynCodeModeService();
    }

    public int WarmSessionCount
    {
        get
        {
            lock (_sync)
            {
                return _registry.SessionCount;
            }
        }
    }

    public int WarmBakeCount
    {
        get
        {
            lock (_sync)
            {
                return _registry.BakeCount;
            }
        }
    }

    internal WarmSessionRegistry Registry => _registry;
    internal WalkCycleBakerService WalkBaker => _walkBaker;
    internal WalkQualityMetricsService WalkMetrics => _walkMetrics;
    internal WalkObjectiveEvaluator WalkEvaluator => _walkEvaluator;
    internal WalkOptimizerService WalkOptimizer => _walkOptimizer;
    internal WalkOptimizationArtifactService WalkOptimizationArtifacts => _walkOptimizationArtifacts;
    internal PreviewArtifactService PreviewService => _previewService;
    internal StudioProjectService ProjectService => _projectService;
    internal SplitRigDiagnosticsService SplitRigDiagnostics => _splitRigDiagnostics;

    public HostCommandResponse Execute(HostCommandRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        lock (_sync)
        {
            if (_disposed)
            {
                return HostJsonArgs.Fail("Studio Host dispatcher has been disposed.");
            }

            try
            {
                string command = (request.Command ?? string.Empty).Trim().ToLowerInvariant();
                JsonElement args = request.Arguments ?? default;

                return command switch
                {
                    "ping" => HostJsonArgs.Ok(new { status = "ok", warmProjects = _registry.SessionCount }),
                    "project" => HandleProject(args),
                    "cleanup_split" or "cleanup-split" => HandleCleanupSplit(args),
                    "rig" => HandleRig(args),
                    "walk_bake" or "walk-bake" => HandleWalkBake(args),
                    "walk_optimize" or "walk-optimize" => HandleWalkOptimize(args),
                    "preview" => HandlePreview(args),
                    "export" => HandleExport(args),
                    "execute_code" or "execute-code" => HandleExecuteCode(args, cancellationToken),
                    _ => HostJsonArgs.Fail(
                        $"Unknown command '{request.Command}'. "
                        + "Supported: project, cleanup_split, rig, walk_bake, walk_optimize, preview, export, execute_code.")
                };
            }
            catch (Exception ex)
            {
                return HostJsonArgs.Fail(ex.Message);
            }
        }
    }

    private HostCommandResponse HandleProject(JsonElement args)
    {
        string action = HostJsonArgs.GetString(args, "action")?.Trim().ToLowerInvariant() ?? "status";
        string projectPath = HostJsonArgs.RequireString(args, "projectPath");
        string normalizedPath = Path.GetFullPath(projectPath);

        return action switch
        {
            "create" => CreateProject(normalizedPath, args),
            "open" => OpenProject(normalizedPath, HostJsonArgs.GetBool(args, "reload", false)),
            "status" => GetProjectStatus(normalizedPath),
            "import-raw" => ImportRaw(normalizedPath, args),
            "import-walk" => ImportWalk(normalizedPath, args),
            "import-part" => ImportPart(normalizedPath, args),
            "save" => SaveProject(normalizedPath, args),
            "close" => CloseProject(normalizedPath),
            "list-runs" => ListProjectRuns(normalizedPath),
            _ => HostJsonArgs.Fail($"Unknown project action '{action}'.")
        };
    }

    private HostCommandResponse CreateProject(string normalizedPath, JsonElement args)
    {
        string? characterId = HostJsonArgs.GetString(args, "characterId");
        string? displayName = HostJsonArgs.GetString(args, "displayName");
        string? badgeColorHex = HostJsonArgs.GetString(args, "badgeColorHex");
        string? rawImagePath = HostJsonArgs.GetString(args, "rawImagePath");

        WarmProjectSession session = _registry.CreateProject(
            normalizedPath,
            characterId,
            displayName,
            badgeColorHex,
            rawImagePath);

        string? calibrationGridPath = SaveFrontCalibrationGridIfAvailable(session);
        return HostJsonArgs.Ok(BuildProjectSummary(session, null, wasWarm: false, calibrationGridPath));
    }

    private HostCommandResponse OpenProject(string normalizedPath, bool reload)
    {
        bool wasWarm = !reload && _registry.ContainsProject(normalizedPath);
        WarmProjectSession session = _registry.OpenProject(normalizedPath, reload);
        return HostJsonArgs.Ok(BuildProjectSummary(session, null, wasWarm));
    }

    private HostCommandResponse GetProjectStatus(string normalizedPath)
    {
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out bool wasWarm);
        return HostJsonArgs.Ok(BuildProjectSummary(session, null, wasWarm));
    }

    private HostCommandResponse ImportRaw(string normalizedPath, JsonElement args)
    {
        string imagePath = HostJsonArgs.GetString(args, "imagePath") ?? HostJsonArgs.RequireString(args, "rawImagePath");
        return ImportAndSave(normalizedPath, workspace => workspace.LoadRawImage(imagePath), isWalkImport: false);
    }

    private HostCommandResponse ImportWalk(string normalizedPath, JsonElement args)
    {
        string imagePath = HostJsonArgs.RequireString(args, "imagePath");
        return ImportAndSave(normalizedPath, workspace => workspace.LoadWalkSourceImage(imagePath), isWalkImport: true);
    }

    private HostCommandResponse ImportPart(string normalizedPath, JsonElement args)
    {
        string partName = HostJsonArgs.RequireString(args, "part");
        string imagePath = HostJsonArgs.RequireString(args, "imagePath");
        bool requiresBackgroundRemoval = HostJsonArgs.GetBool(args, "requiresBackgroundRemoval", true);

        if (!Enum.TryParse<CharacterPartKind>(partName, ignoreCase: true, out CharacterPartKind partKind))
        {
            return HostJsonArgs.Fail($"Invalid CharacterPartKind '{partName}'.");
        }

        return ImportAndSave(
            normalizedPath,
            workspace => workspace.SetPartOverride(partKind, imagePath, requiresBackgroundRemoval),
            isWalkImport: false);
    }

    private HostCommandResponse ImportAndSave(
        string normalizedPath,
        Action<StudioWorkspaceService> applyImport,
        bool isWalkImport)
    {
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out _);
        applyImport(session.Workspace);
        StudioProjectManifest manifest = _projectService.SaveProject(
            normalizedPath,
            session.Workspace,
            session.CharacterId,
            session.DisplayName,
            session.BadgeColorHex);

        string? calibrationGridPath = isWalkImport
            ? SaveWalkCalibrationGridIfAvailable(session)
            : SaveFrontCalibrationGridIfAvailable(session);
        return HostJsonArgs.Ok(BuildProjectSummary(session, manifest, wasWarm: true, calibrationGridPath));
    }

    private HostCommandResponse SaveProject(string normalizedPath, JsonElement args)
    {
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out _);
        string characterId = HostJsonArgs.GetString(args, "characterId") ?? session.CharacterId;
        string displayName = HostJsonArgs.GetString(args, "displayName") ?? session.DisplayName;
        string? badgeColorHex = HostJsonArgs.GetString(args, "badgeColorHex") ?? session.BadgeColorHex;

        session.CharacterId = characterId;
        session.DisplayName = displayName;
        session.BadgeColorHex = badgeColorHex;

        StudioProjectManifest manifest = _projectService.SaveProject(
            normalizedPath,
            session.Workspace,
            characterId,
            displayName,
            badgeColorHex);

        return HostJsonArgs.Ok(BuildProjectSummary(session, manifest, wasWarm: true));
    }

    private HostCommandResponse CloseProject(string normalizedPath)
    {
        bool closed = _registry.CloseSession(normalizedPath);
        return HostJsonArgs.Ok(new
        {
            projectPath = normalizedPath,
            closed,
            warmProjects = _registry.SessionCount
        });
    }

    private HostCommandResponse ListProjectRuns(string normalizedPath)
    {
        IReadOnlyList<RunArtifactManifest> runs = _projectService.ListRuns(normalizedPath);
        return HostJsonArgs.Ok(new
        {
            projectPath = normalizedPath,
            runCount = runs.Count,
            runs
        });
    }

    private HostCommandResponse HandleCleanupSplit(JsonElement args)
    {
        string normalizedPath = Path.GetFullPath(HostJsonArgs.RequireString(args, "projectPath"));
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out bool wasWarm);
        return _rigAndSplitHandler.ExecuteCleanupSplit(
            session,
            normalizedPath,
            wasWarm,
            args,
            SaveFrontCalibrationGridIfAvailable);
    }

    private HostCommandResponse HandleRig(JsonElement args)
    {
        string normalizedPath = Path.GetFullPath(HostJsonArgs.RequireString(args, "projectPath"));
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out bool wasWarm);
        return _rigAndSplitHandler.ExecuteRig(session, normalizedPath, wasWarm, args);
    }

    private HostCommandResponse HandleWalkBake(JsonElement args)
    {
        string normalizedPath = Path.GetFullPath(HostJsonArgs.RequireString(args, "projectPath"));
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out bool wasWarm);
        return _walkBakeHandler.Execute(session, normalizedPath, wasWarm, args);
    }

    private HostCommandResponse HandleWalkOptimize(JsonElement args)
    {
        string normalizedPath = Path.GetFullPath(HostJsonArgs.RequireString(args, "projectPath"));
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out bool wasWarm);
        return _walkOptimizeHandler.Execute(session, normalizedPath, wasWarm, args);
    }

    private HostCommandResponse HandlePreview(JsonElement args)
    {
        string normalizedPath = Path.GetFullPath(HostJsonArgs.RequireString(args, "projectPath"));
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out bool wasWarm);

        PreviewAnimationState state = PreviewAnimationState.Idle;
        string? stateArg = HostJsonArgs.GetString(args, "state");
        if (!string.IsNullOrWhiteSpace(stateArg)
            && !Enum.TryParse(stateArg, ignoreCase: true, out state))
        {
            return HostJsonArgs.Fail($"Invalid preview state '{stateArg}'.");
        }

        var request = new RunArtifactRequest
        {
            State = state,
            FrameCount = HostJsonArgs.GetInt(args, "frames", RunArtifactRequest.DefaultFrameCount),
            Fps = HostJsonArgs.GetInt(args, "fps", RunArtifactRequest.DefaultFps),
            FrameWidth = HostJsonArgs.GetInt(args, "width", RunArtifactRequest.DefaultFrameWidth),
            FrameHeight = HostJsonArgs.GetInt(args, "height", RunArtifactRequest.DefaultFrameHeight),
            Label = HostJsonArgs.GetString(args, "label"),
            IsPinned = HostJsonArgs.GetBool(args, "pin", false),
            Kind = "preview"
        };

        RunArtifactResult result = _previewService.GenerateRunArtifact(session.Workspace, request, normalizedPath);
        bool includeImage = HostJsonArgs.GetBool(args, "includeImage", false);

        return HostJsonArgs.Ok(new
        {
            projectPath = normalizedPath,
            wasWarm,
            runId = result.RunId,
            runDirectory = result.RunDirectory,
            contactSheetPath = result.ContactSheetPath,
            diagnosticOverlayPath = result.DiagnosticOverlayPath,
            animatedPreviewPath = result.AnimatedPreviewPath,
            metricsPath = result.MetricsPath,
            metrics = result.Metrics
        }, includeImage ? result.ContactSheetPath : null);
    }

    private HostCommandResponse HandleExport(JsonElement args)
    {
        string normalizedPath = Path.GetFullPath(HostJsonArgs.RequireString(args, "projectPath"));
        WarmProjectSession session = EnsureWarmSession(normalizedPath, out bool wasWarm);

        string outputRoot = HostJsonArgs.RequireString(args, "outputRoot");
        string characterId = HostJsonArgs.GetString(args, "characterId") ?? session.CharacterId;
        string displayName = HostJsonArgs.GetString(args, "displayName") ?? session.DisplayName;
        string? badgeColorHex = HostJsonArgs.GetString(args, "badgeColorHex") ?? session.BadgeColorHex;

        CharacterPackExportResult exportResult = session.Workspace.ExportPack(
            characterId,
            displayName,
            outputRoot,
            badgeColorHex);

        RunArtifactManifest? protectedRun = _projectService.MarkLatestRunExported(normalizedPath);

        return HostJsonArgs.Ok(new
        {
            projectPath = normalizedPath,
            wasWarm,
            characterId = exportResult.AnimationConfig.CharacterId,
            displayName = exportResult.AnimationConfig.DisplayName,
            badgeColorHex = exportResult.AnimationConfig.BadgeColorHex,
            characterDirectory = exportResult.CharacterDirectory,
            exportedFiles = exportResult.ExportedFiles,
            exportedRunId = protectedRun?.RunId
        });
    }

    private HostCommandResponse HandleExecuteCode(JsonElement args, CancellationToken cancellationToken)
    {
        string code = HostJsonArgs.RequireString(args, "code");
        int timeoutSeconds = HostJsonArgs.GetInt(
            args,
            "timeoutSeconds",
            RoslynCodeModeService.DefaultTimeoutSeconds);

        CodeModeExecutionResult result = _codeModeService.Execute(this, code, timeoutSeconds, cancellationToken);
        if (string.Equals(result.Status, CodeModeExecutionResult.StatusOk, StringComparison.Ordinal))
        {
            return HostJsonArgs.Ok(result);
        }

        return HostJsonArgs.FailWithPayload(result.Error ?? "Code execution failed.", result);
    }

    internal void ApplyPersistedWalkBake(
        WarmProjectSession session,
        WalkBakeResult bakeResult,
        GaitProfile gaitProfile,
        int frameCount,
        int fps,
        int frameWidth,
        int frameHeight,
        OptimizationObjective? objective = null,
        int? seed = null)
    {
        WalkProjectSettings current = session.Workspace.WalkSettings;
        session.Workspace.SetBakedWalkSheet(bakeResult);
        session.Workspace.WalkSettings = current with
        {
            BakeMode = WalkBakeMode.MeshBone,
            FrameCount = frameCount,
            Fps = fps,
            FrameWidth = frameWidth,
            FrameHeight = frameHeight,
            OptimizationStylePreset = objective?.PresetName ?? current.OptimizationStylePreset,
            OptimizationSeed = seed ?? current.OptimizationSeed,
            OptimizationObjectiveWeights = objective?.ToWeightDictionary() ?? current.OptimizationObjectiveWeights,
            GaitProfile = gaitProfile,
            GaitParameters = gaitProfile.ToParameterDictionary()
        };
    }

    private WarmProjectSession EnsureWarmSession(string normalizedPath, out bool wasWarm)
    {
        return _registry.EnsureSession(normalizedPath, out wasWarm);
    }

    private static string? SaveFrontCalibrationGridIfAvailable(WarmProjectSession session)
    {
        using SKBitmap? grid = session.Workspace.RenderCalibrationGrid(includeEstimate: true);
        if (grid is null)
        {
            return null;
        }

        string outputPath = Path.Combine(session.ProjectDirectory, "sources", "calibration-grid.png");
        HostJsonArgs.WritePngAtomically(grid, outputPath);
        return outputPath;
    }

    private static string? SaveWalkCalibrationGridIfAvailable(WarmProjectSession session)
    {
        using SKBitmap? grid = session.Workspace.RenderWalkCalibrationGrid(includeEstimate: true);
        if (grid is null)
        {
            return null;
        }

        string outputPath = Path.Combine(session.ProjectDirectory, "sources", "walk-calibration-grid.png");
        HostJsonArgs.WritePngAtomically(grid, outputPath);
        return outputPath;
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
            walkInitialGuesses = session.Workspace.LastWalkRigEstimate ?? session.Workspace.WalkSettings.BoneRig,
            splitBounds = session.Workspace.SplitBounds,
            rigConfig = session.Workspace.RigConfig,
            updatedUtc = manifest?.UpdatedUtc
        };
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
            _registry.Dispose();
        }
    }
}
