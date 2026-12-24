using System;
using System.IO;
using System.Text.Json;
using SkiaSharp;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Handles the <c>walk_bake</c> (mesh mode) command for <see cref="StudioHostDispatcher"/>,
/// persisting <see cref="GaitProfile"/> settings, baking the aligned walk strip, computing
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
        if (mode != "mesh")
        {
            return HostJsonArgs.Fail($"Unsupported walk_bake mode '{mode}'. Only 'mesh' is supported.");
        }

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
            session.Workspace.WalkSourceBitmap is not null
                ? current.RequiresBackgroundRemoval
                : false);

        session.Workspace.WalkSettings = new WalkProjectSettings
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
            GridColumns = current.GridColumns,
            GridRows = current.GridRows,
            SourceImageRelativePath = current.SourceImageRelativePath,
            OptimizationStylePreset = current.OptimizationStylePreset,
            OptimizationSeed = current.OptimizationSeed,
            GaitProfile = updatedGait,
            GaitParameters = updatedGait.ToParameterDictionary(),
            OptimizationObjectiveWeights = current.OptimizationObjectiveWeights
        };

        _projectService.SaveProject(
            normalizedProjectPath,
            session.Workspace,
            session.CharacterId,
            session.DisplayName,
            session.BadgeColorHex);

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

        WalkBakeResult bakeResult = _walkBaker.BakeFromMesh(request);
        session.Workspace.SetBakedWalkSheet(bakeResult);

        WalkTier1Metrics tier1 = _metricsService.ComputeTier1Analytic(updatedRig, updatedGait);
        WalkTier2Metrics tier2 = _metricsService.ComputeTier2Pixel(
            bakeResult.SheetBitmap,
            bakeResult.Config.FrameCount,
            bakeResult.Config.FrameWidth,
            bakeResult.Config.FrameHeight,
            updatedGait.AnchorPoint,
            session.Workspace.CleanupOptions.AlphaCutoff);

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

    private string SaveWalkDiagnosticOverlay(
        string projectDirectory,
        SKBitmap walkSource,
        WalkBoneRig boneRig,
        GaitProfile gaitProfile)
    {
        string diagnosticsDir = Path.Combine(projectDirectory, DiagnosticsFolderName);
        Directory.CreateDirectory(diagnosticsDir);
        string outputPath = Path.Combine(diagnosticsDir, WalkDiagnosticFileName);

        using SKBitmap overlay = _overlayRenderer.RenderWalkOverlay(walkSource, boneRig, gaitProfile);
        using SKImage image = SKImage.FromBitmap(overlay);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream stream = File.Create(outputPath);
        data.SaveTo(stream);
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
