using System;
using System.Globalization;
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

        string mode = (GetString(args, "mode") ?? "mesh").Trim().ToLowerInvariant();
        if (mode != "mesh")
        {
            return Fail($"Unsupported walk_bake mode '{mode}'. Only 'mesh' is supported.");
        }

        SKBitmap? sourceBitmap = session.Workspace.WalkSourceBitmap ?? session.Workspace.CleanedPreviewBitmap;
        if (sourceBitmap is null)
        {
            return Fail("No walk source image or raw character image is loaded in the project.");
        }

        WalkProjectSettings current = session.Workspace.WalkSettings;
        WalkBoneRig updatedRig = MergeBoneRig(current.BoneRig, args);
        GaitProfile updatedGait = MergeGaitProfile(current.GaitProfile, args);
        WalkEyeSocketSpec updatedEyes = MergeEyeSockets(current.EyeSockets, args);

        int frameCount = GetInt(args, "frames", GetInt(args, "frameCount", current.FrameCount));
        int fps = GetInt(args, "fps", current.Fps);
        int frameWidth = GetInt(args, "width", GetInt(args, "frameWidth", current.FrameWidth));
        int frameHeight = GetInt(args, "height", GetInt(args, "frameHeight", current.FrameHeight));
        bool eyeTrackingInWalk = GetBool(args, "eyeTrackingInWalk", current.EyeTrackingInWalk);
        bool requiresBackgroundRemoval = GetBool(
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

        bool includeImage = GetBool(args, "includeImage", false);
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

        return Ok(payload, includeImage ? overlayPath : null);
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
            DutyFactor = GetDouble(args, "dutyFactor", baseProfile.DutyFactor),
            FrontLeftPhaseOffset = GetDouble(args, "frontLeftPhaseOffset", baseProfile.FrontLeftPhaseOffset),
            BackRightPhaseOffset = GetDouble(args, "backRightPhaseOffset", baseProfile.BackRightPhaseOffset),
            FrontRightPhaseOffset = GetDouble(args, "frontRightPhaseOffset", baseProfile.FrontRightPhaseOffset),
            BackLeftPhaseOffset = GetDouble(args, "backLeftPhaseOffset", baseProfile.BackLeftPhaseOffset),
            LegStrideAmplitudeX = GetDouble(args, "legStrideAmplitudeX", baseProfile.LegStrideAmplitudeX),
            LegLiftAmplitudeY = GetDouble(args, "legLiftAmplitudeY", baseProfile.LegLiftAmplitudeY),
            HeadBobAmplitudeX = GetDouble(args, "headBobAmplitudeX", baseProfile.HeadBobAmplitudeX),
            HeadBobAmplitudeY = GetDouble(args, "headBobAmplitudeY", baseProfile.HeadBobAmplitudeY),
            TailSwayAmplitudeX = GetDouble(args, "tailSwayAmplitudeX", baseProfile.TailSwayAmplitudeX),
            TailSwayAmplitudeY = GetDouble(args, "tailSwayAmplitudeY", baseProfile.TailSwayAmplitudeY),
            LegInfluenceSigma = GetDouble(args, "legInfluenceSigma", baseProfile.LegInfluenceSigma),
            TailInfluenceSigma = GetDouble(args, "tailInfluenceSigma", baseProfile.TailInfluenceSigma),
            HeadInfluenceSigma = GetDouble(args, "headInfluenceSigma", baseProfile.HeadInfluenceSigma),
            GridColumns = GetInt(args, "gridColumns", baseProfile.GridColumns),
            GridRows = GetInt(args, "gridRows", baseProfile.GridRows),
            AnchorPoint = ReadPoint(args, "anchorX", "anchorY", baseProfile.AnchorPoint)
        }.Normalized();
    }

    private static WalkEyeSocketSpec MergeEyeSockets(WalkEyeSocketSpec current, JsonElement args)
    {
        return new WalkEyeSocketSpec
        {
            LeftX = GetDouble(args, "walkLeftEyeX", current.LeftX),
            LeftY = GetDouble(args, "walkLeftEyeY", current.LeftY),
            RightX = GetDouble(args, "walkRightEyeX", current.RightX),
            RightY = GetDouble(args, "walkRightEyeY", current.RightY),
            Rx = GetDouble(args, "walkEyeRx", current.Rx),
            Ry = GetDouble(args, "walkEyeRy", current.Ry)
        }.Clamp();
    }

    private static WalkNormalizedPoint ReadPoint(
        JsonElement args,
        string xProp,
        string yProp,
        WalkNormalizedPoint fallback)
    {
        double x = GetDouble(args, xProp, fallback.X);
        double y = GetDouble(args, yProp, fallback.Y);
        return new WalkNormalizedPoint(x, y).Clamp();
    }

    private static HostCommandResponse Ok(object payload, string? inlineImagePath = null)
    {
        return new HostCommandResponse
        {
            Success = true,
            Payload = JsonSerializer.SerializeToElement(payload, StudioHostDispatcher.JsonOptions),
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
}
