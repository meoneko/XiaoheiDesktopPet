using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using SkiaSharp;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Handles the <c>walk_bake</c> (mesh mode) command for <see cref="StudioHostDispatcher"/>,
/// validating before persisting <see cref="GaitProfile"/> and baked walk sheets, computing
/// Tier-1 and Tier-2 smoothness metrics, and rendering the walk <c>Diagnostic Overlay</c>.
/// </summary>
public sealed class WalkBakeCommandHandler
{
    private const string DiagnosticsFolderName = "diagnostics";
    private const string WalkDiagnosticFileName = "walk-diagnostic-overlay.png";

    private readonly WalkCycleBakerService _walkBaker;
    private readonly WalkQualityMetricsService _metricsService;
    private readonly DiagnosticOverlayRenderer _overlayRenderer;
    private readonly StudioProjectService _projectService;

    public WalkBakeCommandHandler(
        WalkCycleBakerService walkBaker,
        WalkQualityMetricsService metricsService,
        DiagnosticOverlayRenderer overlayRenderer,
        StudioProjectService projectService)
    {
        _walkBaker = walkBaker ?? throw new ArgumentNullException(nameof(walkBaker));
        _metricsService = metricsService ?? throw new ArgumentNullException(nameof(metricsService));
        _overlayRenderer = overlayRenderer ?? throw new ArgumentNullException(nameof(overlayRenderer));
        _projectService = projectService ?? throw new ArgumentNullException(nameof(projectService));
    }

    public HostCommandResponse Execute(
        WarmProjectSession session,
        string normalizedProjectPath,
        bool wasWarm,
        JsonElement args)
    {
        ArgumentNullException.ThrowIfNull(session);

        string mode = (HostJsonArgs.GetString(args, "mode") ?? "mesh").Trim().ToLowerInvariant();
        if (mode == "mesh")
        {
            return ExecuteMeshBake(session, normalizedProjectPath, wasWarm, args);
        }

        if ((mode == "grid") || (mode == "sheet") || (mode == "grid_sheet"))
        {
            return ExecuteGridBake(session, normalizedProjectPath, wasWarm, args);
        }

        return HostJsonArgs.Fail($"Unsupported walk_bake mode '{mode}'. Supported modes: 'mesh', 'grid'.");
    }

    private HostCommandResponse ExecuteMeshBake(
        WarmProjectSession session,
        string normalizedProjectPath,
        bool wasWarm,
        JsonElement args)
    {

        SKBitmap? sourceBitmap = session.Workspace.WalkSourceBitmap ?? session.Workspace.CleanedPreviewBitmap;
        if (sourceBitmap is null)
        {
            return HostJsonArgs.Fail("No walk source image or raw character image is loaded in the project.");
        }

        WalkProjectSettings current = session.Workspace.WalkSettings;
        WalkBoneRig updatedRig = MergeBoneRig(current.BoneRig, args);
        GaitProfile updatedGait = MergeGaitProfile(current.GaitProfile, args);
        WalkEyeSocketSpec updatedEyes = MergeEyeSockets(current.EyeSockets, args);

        int frameCount = HostJsonArgs.GetInt(args, "frames", HostJsonArgs.GetInt(args, "frameCount", current.FrameCount));
        int fps = HostJsonArgs.GetInt(args, "fps", current.Fps);
        int frameWidth = HostJsonArgs.GetInt(args, "width", HostJsonArgs.GetInt(args, "frameWidth", current.FrameWidth));
        int frameHeight = HostJsonArgs.GetInt(args, "height", HostJsonArgs.GetInt(args, "frameHeight", current.FrameHeight));
        bool eyeTrackingInWalk = HostJsonArgs.GetBool(args, "eyeTrackingInWalk", current.EyeTrackingInWalk);
        bool requiresBackgroundRemoval = HostJsonArgs.GetBool(
            args,
            "requiresBackgroundRemoval",
            session.Workspace.WalkSourceBitmap is not null && current.RequiresBackgroundRemoval);

        var request = new WalkMeshBakeRequest
        {
            SourceImage = sourceBitmap,
            BoneRig = updatedRig,
            GaitProfile = updatedGait,
            FrameCount = frameCount,
            Fps = fps,
            FrameWidth = frameWidth,
            FrameHeight = frameHeight,
            RequiresBackgroundRemoval = requiresBackgroundRemoval,
            EyeTrackingInWalk = eyeTrackingInWalk,
            EyeSockets = updatedEyes,
            CleanupOptions = session.Workspace.CleanupOptions
        };

        // Validate and bake BEFORE mutating or saving project state so invalid args never corrupt studio-project.json.
        WalkBakeResult bakeResult = _walkBaker.BakeFromMesh(request);
        WalkProjectSettings updatedSettings = current with
        {
            BakeMode = WalkBakeMode.MeshBone,
            BoneRig = updatedRig,
            EyeSockets = updatedEyes,
            EyeTrackingInWalk = eyeTrackingInWalk,
            RequiresBackgroundRemoval = requiresBackgroundRemoval,
            FrameCount = frameCount,
            Fps = fps,
            FrameWidth = frameWidth,
            FrameHeight = frameHeight,
            GaitProfile = updatedGait,
            GaitParameters = updatedGait.ToParameterDictionary()
        };

        WalkTier2Metrics tier2 = PersistAndMeasure(
            session,
            normalizedProjectPath,
            bakeResult,
            updatedSettings,
            updatedGait.AnchorPoint);

        WalkTier1Metrics tier1 = _metricsService.ComputeTier1Analytic(updatedRig, updatedGait);

        string overlayPath = SaveWalkDiagnosticOverlay(
            normalizedProjectPath,
            sourceBitmap,
            updatedRig,
            updatedGait);

        bool includeImage = HostJsonArgs.GetBool(args, "includeImage", false);
        var payload = new
        {
            projectPath = normalizedProjectPath,
            wasWarm,
            mode = "mesh",
            walkSheetConfig = bakeResult.Config,
            boneRig = updatedRig,
            gaitProfile = updatedGait,
            tier1Metrics = tier1,
            tier2Metrics = tier2,
            diagnosticOverlayPath = overlayPath
        };

        return HostJsonArgs.Ok(payload, includeImage ? overlayPath : null);
    }

    private WalkTier2Metrics PersistAndMeasure(
        WarmProjectSession session,
        string normalizedProjectPath,
        WalkBakeResult bakeResult,
        WalkProjectSettings updatedSettings,
        WalkNormalizedPoint anchorPoint)
    {
        session.Workspace.SetBakedWalkSheet(bakeResult);
        session.Workspace.WalkSettings = updatedSettings;

        _projectService.SaveProject(
            normalizedProjectPath,
            session.Workspace,
            session.CharacterId,
            session.DisplayName,
            session.BadgeColorHex);

        return _metricsService.ComputeTier2Pixel(
            bakeResult.SheetBitmap,
            bakeResult.Config.FrameCount,
            bakeResult.Config.FrameWidth,
            bakeResult.Config.FrameHeight,
            anchorPoint,
            session.Workspace.CleanupOptions.AlphaCutoff);
    }

    private HostCommandResponse ExecuteGridBake(
        WarmProjectSession session,
        string normalizedProjectPath,
        bool wasWarm,
        JsonElement args)
    {
        SKBitmap? gridBitmap = session.Workspace.WalkSourceBitmap ?? session.Workspace.CleanedPreviewBitmap;
        if (gridBitmap is null)
        {
            return HostJsonArgs.Fail("No walk grid sheet image is loaded in the project.");
        }

        WalkProjectSettings current = session.Workspace.WalkSettings;
        int columns = HostJsonArgs.GetInt(args, "gridColumns", HostJsonArgs.GetInt(args, "columns", current.GridColumns));
        int rows = HostJsonArgs.GetInt(args, "gridRows", HostJsonArgs.GetInt(args, "rows", current.GridRows));
        int? sourceFrameCount = TryGetOptionalInt(args, "sourceFrames") ?? TryGetOptionalInt(args, "frames");
        int? targetFrameCount = TryGetOptionalInt(args, "targetFrames") ?? TryGetOptionalInt(args, "targetFrameCount");
        int fps = HostJsonArgs.GetInt(args, "fps", current.Fps);
        int frameWidth = HostJsonArgs.GetInt(args, "width", HostJsonArgs.GetInt(args, "frameWidth", current.FrameWidth));
        int frameHeight = HostJsonArgs.GetInt(args, "height", HostJsonArgs.GetInt(args, "frameHeight", current.FrameHeight));
        bool eyeTrackingInWalk = HostJsonArgs.GetBool(args, "eyeTrackingInWalk", current.EyeTrackingInWalk);
        bool requiresBackgroundRemoval = HostJsonArgs.GetBool(
            args,
            "requiresBackgroundRemoval",
            current.RequiresBackgroundRemoval);
        bool autoFallback = HostJsonArgs.GetBool(args, "autoFallbackToSource", current.AutoFallbackToSource);

        WalkInterpolationEngine engine = ParseInterpolationEngine(
            HostJsonArgs.GetString(args, "interpolator"),
            current.InterpolationEngine);

        WalkNormalizedPoint anchor = ReadPoint(args, "anchorX", "anchorY", current.GaitProfile.AnchorPoint);
        WalkEyeSocketSpec updatedEyes = MergeEyeSockets(current.EyeSockets, args);
        List<GridFrameLandmarks> landmarks = ResolveGridLandmarks(args, current.GridSheetLandmarks);
        var thresholds = new SynthesisQualityThresholds
        {
            MaxGhostingScore = HostJsonArgs.GetDouble(
                args,
                "maxGhostingScore",
                SynthesisQualityThresholds.DefaultMaxGhostingScore),
            MaxEdgeSharpnessDrop = HostJsonArgs.GetDouble(
                args,
                "maxEdgeSharpnessDrop",
                SynthesisQualityThresholds.DefaultMaxEdgeSharpnessDrop),
            MaxOcclusionRatio = HostJsonArgs.GetDouble(
                args,
                "maxOcclusionRatio",
                SynthesisQualityThresholds.DefaultMaxOcclusionRatio)
        }.Clamp();

        var request = new WalkSheetImportRequest
        {
            GridSheetImage = gridBitmap,
            Columns = columns,
            Rows = rows,
            FrameCount = sourceFrameCount,
            TargetFrameCount = targetFrameCount,
            Fps = fps,
            FrameWidth = frameWidth,
            FrameHeight = frameHeight,
            RequiresBackgroundRemoval = requiresBackgroundRemoval,
            EyeTrackingInWalk = eyeTrackingInWalk,
            EyeSockets = updatedEyes,
            CleanupOptions = session.Workspace.CleanupOptions,
            AnchorPoint = anchor,
            InterpolationEngine = engine,
            Landmarks = landmarks.Count > 0 ? landmarks : null,
            AutoFallbackToSource = autoFallback,
            QualityThresholds = thresholds
        };

        WalkBakeResult bakeResult = _walkBaker.BakeFromGridSheet(request);
        WalkProjectSettings updatedSettings = current with
        {
            BakeMode = WalkBakeMode.SheetImport,
            GridColumns = columns,
            GridRows = rows,
            InterpolationEngine = engine,
            AutoFallbackToSource = autoFallback,
            EyeSockets = updatedEyes,
            EyeTrackingInWalk = eyeTrackingInWalk,
            RequiresBackgroundRemoval = requiresBackgroundRemoval,
            FrameCount = bakeResult.Config.FrameCount,
            Fps = fps,
            FrameWidth = frameWidth,
            FrameHeight = frameHeight,
            GridSheetLandmarks = landmarks
        };

        WalkTier2Metrics tier2 = PersistAndMeasure(
            session,
            normalizedProjectPath,
            bakeResult,
            updatedSettings,
            anchor);

        string overlayPath = Path.Combine(normalizedProjectPath, DiagnosticsFolderName, WalkDiagnosticFileName);
        using (SKBitmap overlay = _overlayRenderer.RenderGridSheetOverlay(
            gridBitmap,
            columns,
            rows,
            bakeResult.GridDiagnostics,
            landmarks.Count > 0 ? landmarks : null))
        {
            HostJsonArgs.WritePngAtomically(overlay, overlayPath);
        }

        bool includeImage = HostJsonArgs.GetBool(args, "includeImage", false);
        var payload = new
        {
            projectPath = normalizedProjectPath,
            wasWarm,
            mode = "grid",
            walkSheetConfig = bakeResult.Config,
            interpolator = bakeResult.GridDiagnostics?.InterpolatorName ?? engine.ToString(),
            usedFallbackToSource = bakeResult.GridDiagnostics?.UsedFallbackToSource ?? false,
            fallbackReason = bakeResult.GridDiagnostics?.FallbackReason,
            landmarks,
            perPairDiagnostics = bakeResult.GridDiagnostics?.PerPairDiagnostics
                ?? Array.Empty<PairSynthesisDiagnostic>(),
            tier2Metrics = tier2,
            diagnosticOverlayPath = overlayPath
        };

        return HostJsonArgs.Ok(payload, includeImage ? overlayPath : null);
    }

    private static List<GridFrameLandmarks> ResolveGridLandmarks(
        JsonElement args,
        IReadOnlyList<GridFrameLandmarks>? existing)
    {
        if ((args.ValueKind == JsonValueKind.Object)
            && args.TryGetProperty("landmarks", out JsonElement landmarksEl)
            && (landmarksEl.ValueKind == JsonValueKind.Array))
        {
            List<GridFrameLandmarks>? parsed = JsonSerializer.Deserialize<List<GridFrameLandmarks>>(
                landmarksEl.GetRawText(),
                StudioHostDispatcher.JsonOptions);
            var clamped = new List<GridFrameLandmarks>();
            if (parsed is not null)
            {
                foreach (GridFrameLandmarks item in parsed)
                {
                    if (item is not null)
                    {
                        clamped.Add(item.Clamp());
                    }
                }
            }

            return clamped;
        }

        return existing is not null
            ? new List<GridFrameLandmarks>(existing)
            : new List<GridFrameLandmarks>();
    }

    private static int? TryGetOptionalInt(JsonElement args, string name)
    {
        if (args.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!args.TryGetProperty(name, out JsonElement prop) || (prop.ValueKind != JsonValueKind.Number))
        {
            return null;
        }

        return prop.TryGetInt32(out int val) ? val : null;
    }

    private static WalkInterpolationEngine ParseInterpolationEngine(string? raw, WalkInterpolationEngine fallback)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        return raw.Trim().ToLowerInvariant() switch
        {
            "flow" or "flowmeshwarp" or "flow_mesh_warp" => WalkInterpolationEngine.FlowMeshWarp,
            "landmark" or "landmarkmeshwarp" or "landmark_mesh_warp" => WalkInterpolationEngine.LandmarkMeshWarp,
            _ => fallback
        };
    }

    private string SaveWalkDiagnosticOverlay(
        string projectDirectory,
        SKBitmap walkSource,
        WalkBoneRig boneRig,
        GaitProfile gaitProfile)
    {
        string outputPath = Path.Combine(projectDirectory, DiagnosticsFolderName, WalkDiagnosticFileName);
        using SKBitmap overlay = _overlayRenderer.RenderWalkOverlay(walkSource, boneRig, gaitProfile);
        HostJsonArgs.WritePngAtomically(overlay, outputPath);
        return outputPath;
    }

    private static WalkBoneRig MergeBoneRig(WalkBoneRig current, JsonElement args)
    {
        return new WalkBoneRig
        {
            FrontLeftLeg = ReadPoint(args, "frontLeftLegX", "frontLeftLegY", current.FrontLeftLeg),
            FrontRightLeg = ReadPoint(args, "frontRightLegX", "frontRightLegY", current.FrontRightLeg),
            BackLeftLeg = ReadPoint(args, "backLeftLegX", "backLeftLegY", current.BackLeftLeg),
            BackRightLeg = ReadPoint(args, "backRightLegX", "backRightLegY", current.BackRightLeg),
            Tail = ReadPoint(args, "tailX", "tailY", current.Tail),
            Head = ReadPoint(args, "headX", "headY", current.Head)
        };
    }

    private static GaitProfile MergeGaitProfile(GaitProfile current, JsonElement args)
    {
        GaitProfile baseProfile = (current ?? GaitProfile.CreateDefault()).Normalized();
        return new GaitProfile
        {
            DutyFactor = HostJsonArgs.GetDouble(args, "dutyFactor", baseProfile.DutyFactor),
            FrontLeftPhaseOffset = HostJsonArgs.GetDouble(args, "frontLeftPhaseOffset", baseProfile.FrontLeftPhaseOffset),
            BackRightPhaseOffset = HostJsonArgs.GetDouble(args, "backRightPhaseOffset", baseProfile.BackRightPhaseOffset),
            FrontRightPhaseOffset = HostJsonArgs.GetDouble(args, "frontRightPhaseOffset", baseProfile.FrontRightPhaseOffset),
            BackLeftPhaseOffset = HostJsonArgs.GetDouble(args, "backLeftPhaseOffset", baseProfile.BackLeftPhaseOffset),
            LegStrideAmplitudeX = HostJsonArgs.GetDouble(args, "legStrideAmplitudeX", baseProfile.LegStrideAmplitudeX),
            LegLiftAmplitudeY = HostJsonArgs.GetDouble(args, "legLiftAmplitudeY", baseProfile.LegLiftAmplitudeY),
            HeadBobAmplitudeX = HostJsonArgs.GetDouble(args, "headBobAmplitudeX", baseProfile.HeadBobAmplitudeX),
            HeadBobAmplitudeY = HostJsonArgs.GetDouble(args, "headBobAmplitudeY", baseProfile.HeadBobAmplitudeY),
            TailSwayAmplitudeX = HostJsonArgs.GetDouble(args, "tailSwayAmplitudeX", baseProfile.TailSwayAmplitudeX),
            TailSwayAmplitudeY = HostJsonArgs.GetDouble(args, "tailSwayAmplitudeY", baseProfile.TailSwayAmplitudeY),
            LegInfluenceSigma = HostJsonArgs.GetDouble(args, "legInfluenceSigma", baseProfile.LegInfluenceSigma),
            TailInfluenceSigma = HostJsonArgs.GetDouble(args, "tailInfluenceSigma", baseProfile.TailInfluenceSigma),
            HeadInfluenceSigma = HostJsonArgs.GetDouble(args, "headInfluenceSigma", baseProfile.HeadInfluenceSigma),
            GridColumns = HostJsonArgs.GetInt(args, "gridColumns", baseProfile.GridColumns),
            GridRows = HostJsonArgs.GetInt(args, "gridRows", baseProfile.GridRows),
            AnchorPoint = ReadPoint(args, "anchorX", "anchorY", baseProfile.AnchorPoint)
        }.Normalized();
    }

    private static WalkEyeSocketSpec MergeEyeSockets(WalkEyeSocketSpec current, JsonElement args)
    {
        return new WalkEyeSocketSpec
        {
            LeftX = HostJsonArgs.GetDouble(args, "walkLeftEyeX", current.LeftX),
            LeftY = HostJsonArgs.GetDouble(args, "walkLeftEyeY", current.LeftY),
            RightX = HostJsonArgs.GetDouble(args, "walkRightEyeX", current.RightX),
            RightY = HostJsonArgs.GetDouble(args, "walkRightEyeY", current.RightY),
            Rx = HostJsonArgs.GetDouble(args, "walkEyeRx", current.Rx),
            Ry = HostJsonArgs.GetDouble(args, "walkEyeRy", current.Ry)
        }.Clamp();
    }

    private static WalkNormalizedPoint ReadPoint(
        JsonElement args,
        string xProp,
        string yProp,
        WalkNormalizedPoint fallback)
    {
        double x = HostJsonArgs.GetDouble(args, xProp, fallback.X);
        double y = HostJsonArgs.GetDouble(args, yProp, fallback.Y);
        return new WalkNormalizedPoint(x, y).Clamp();
    }
}
