using System;
using System.IO;
using System.Text.Json;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Handles <c>cleanup_split</c> and <c>rig</c> commands for <see cref="StudioHostDispatcher"/>,
/// persisting changes, running split/rig diagnostics, and rendering diagnostic overlays.
/// </summary>
public sealed class RigAndSplitCommandHandler
{
    private const string DiagnosticsFolderName = "diagnostics";

    private readonly SplitRigDiagnosticsService _diagnosticsService;
    private readonly DiagnosticOverlayRenderer _overlayRenderer;
    private readonly StudioProjectService _projectService;

    public RigAndSplitCommandHandler(
        SplitRigDiagnosticsService diagnosticsService,
        DiagnosticOverlayRenderer overlayRenderer,
        StudioProjectService projectService)
    {
        _diagnosticsService = diagnosticsService ?? throw new ArgumentNullException(nameof(diagnosticsService));
        _overlayRenderer = overlayRenderer ?? throw new ArgumentNullException(nameof(overlayRenderer));
        _projectService = projectService ?? throw new ArgumentNullException(nameof(projectService));
    }

    public HostCommandResponse ExecuteCleanupSplit(
        WarmProjectSession session,
        string normalizedPath,
        bool wasWarm,
        JsonElement args,
        Func<WarmProjectSession, string?> saveCalibrationGrid)
    {
        ImageCleanupOptions currentCleanup = session.Workspace.CleanupOptions;
        bool skipBg = HostJsonArgs.GetBool(args, "skipBackgroundRemoval", currentCleanup.SkipBackgroundRemoval);
        var updatedCleanup = new ImageCleanupOptions
        {
            BackgroundColorTolerance = HostJsonArgs.GetInt(
                args, "backgroundColorTolerance", currentCleanup.BackgroundColorTolerance),
            AntiHaloPasses = HostJsonArgs.GetInt(args, "antiHaloPasses", currentCleanup.AntiHaloPasses),
            AntiHaloColorTolerance = HostJsonArgs.GetInt(
                args, "antiHaloColorTolerance", currentCleanup.AntiHaloColorTolerance),
            AlphaCutoff = HostJsonArgs.GetByte(args, "alphaCutoff", currentCleanup.AlphaCutoff),
            SkipBackgroundRemoval = skipBg,
            CropToContentBounds = HostJsonArgs.GetBool(args, "cropToContentBounds", currentCleanup.CropToContentBounds),
            CropPaddingPixels = HostJsonArgs.GetInt(args, "cropPaddingPixels", currentCleanup.CropPaddingPixels),
            TargetMaxWidth = HostJsonArgs.GetNullableInt(args, "targetMaxWidth", currentCleanup.TargetMaxWidth),
            TargetMaxHeight = HostJsonArgs.GetNullableInt(args, "targetMaxHeight", currentCleanup.TargetMaxHeight)
        };

        session.Workspace.RefreshPreview(updatedCleanup);

        if (HostJsonArgs.GetBool(args, "autoEstimate", false))
        {
            session.Workspace.EstimateAndApplyCalibration(applyToWorkspace: true);
        }

        PartSplitBounds currentSplit = session.Workspace.SplitBounds;
        var updatedSplit = new PartSplitBounds
        {
            EarBottomY = HostJsonArgs.GetDouble(args, "earBottomY", currentSplit.EarBottomY),
            HeadBottomY = HostJsonArgs.GetDouble(args, "headBottomY", currentSplit.HeadBottomY),
            LeftEarRightX = HostJsonArgs.GetDouble(args, "leftEarRightX", currentSplit.LeftEarRightX),
            RightEarLeftX = HostJsonArgs.GetDouble(args, "rightEarLeftX", currentSplit.RightEarLeftX),
            TailSplitX = HostJsonArgs.GetDouble(args, "tailSplitX", currentSplit.TailSplitX),
            JointOverlapRatio = HostJsonArgs.GetDouble(args, "jointOverlapRatio", currentSplit.JointOverlapRatio),
            JointFeatherRatio = HostJsonArgs.GetDouble(args, "jointFeatherRatio", currentSplit.JointFeatherRatio)
        }.Normalized();

        session.Workspace.SplitBounds = updatedSplit;
        session.Workspace.EnableAutoSplit = HostJsonArgs.GetBool(
            args,
            "enableAutoSplit",
            session.Workspace.EnableAutoSplit);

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

        string? calibrationGridPath = saveCalibrationGrid(session);
        bool includeImage = HostJsonArgs.GetBool(args, "includeImage", false);

        return HostJsonArgs.Ok(new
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

    public HostCommandResponse ExecuteRig(
        WarmProjectSession session,
        string normalizedPath,
        bool wasWarm,
        JsonElement args)
    {
        CharacterRigConfig cur = session.Workspace.RigConfig;
        session.Workspace.RigConfig = new CharacterRigConfig
        {
            MainCenterX = HostJsonArgs.GetDouble(args, "mainCenterX", cur.MainCenterX),
            NeckPivotX = HostJsonArgs.GetDouble(args, "neckPivotX", cur.NeckPivotX),
            NeckPivotY = HostJsonArgs.GetDouble(args, "neckPivotY", cur.NeckPivotY),
            TailPivotX = HostJsonArgs.GetDouble(args, "tailPivotX", cur.TailPivotX),
            TailPivotY = HostJsonArgs.GetDouble(args, "tailPivotY", cur.TailPivotY),
            EarLeftPivotX = HostJsonArgs.GetDouble(args, "earLeftPivotX", cur.EarLeftPivotX),
            EarLeftPivotY = HostJsonArgs.GetDouble(args, "earLeftPivotY", cur.EarLeftPivotY),
            EarRightPivotX = HostJsonArgs.GetDouble(args, "earRightPivotX", cur.EarRightPivotX),
            EarRightPivotY = HostJsonArgs.GetDouble(args, "earRightPivotY", cur.EarRightPivotY),
            MainLeftEyeX = HostJsonArgs.GetDouble(args, "mainLeftEyeX", cur.MainLeftEyeX),
            MainLeftEyeY = HostJsonArgs.GetDouble(args, "mainLeftEyeY", cur.MainLeftEyeY),
            MainRightEyeX = HostJsonArgs.GetDouble(args, "mainRightEyeX", cur.MainRightEyeX),
            MainRightEyeY = HostJsonArgs.GetDouble(args, "mainRightEyeY", cur.MainRightEyeY),
            MainEyeRx = HostJsonArgs.GetDouble(args, "mainEyeRx", cur.MainEyeRx),
            MainEyeRy = HostJsonArgs.GetDouble(args, "mainEyeRy", cur.MainEyeRy),
            MiniCenterX = HostJsonArgs.GetDouble(args, "miniCenterX", cur.MiniCenterX),
            MiniLeftEyeX = HostJsonArgs.GetDouble(args, "miniLeftEyeX", cur.MiniLeftEyeX),
            MiniLeftEyeY = HostJsonArgs.GetDouble(args, "miniLeftEyeY", cur.MiniLeftEyeY),
            MiniRightEyeX = HostJsonArgs.GetDouble(args, "miniRightEyeX", cur.MiniRightEyeX),
            MiniRightEyeY = HostJsonArgs.GetDouble(args, "miniRightEyeY", cur.MiniRightEyeY),
            MiniEyeRx = HostJsonArgs.GetDouble(args, "miniEyeRx", cur.MiniEyeRx),
            MiniEyeRy = HostJsonArgs.GetDouble(args, "miniEyeRy", cur.MiniEyeRy),
            EyelidColorHex = HostJsonArgs.GetString(args, "eyelidColorHex") ?? cur.EyelidColorHex,
            IrisColorHex = HostJsonArgs.GetString(args, "irisColorHex") ?? cur.IrisColorHex,
            PupilColorHex = HostJsonArgs.GetString(args, "pupilColorHex") ?? cur.PupilColorHex,
            BlushColorHex = HostJsonArgs.GetString(args, "blushColorHex") ?? cur.BlushColorHex
        };

        session.Workspace.FillEyeSocketsSclera = HostJsonArgs.GetBool(
            args,
            "fillEyeSocketsSclera",
            session.Workspace.FillEyeSocketsSclera);
        string? scleraHex = HostJsonArgs.GetString(args, "scleraColorHex");
        if (!string.IsNullOrWhiteSpace(scleraHex))
        {
            session.Workspace.ScleraColorHex = scleraHex;
        }

        bool requiresBgRemoval = HostJsonArgs.GetBool(args, "requiresBackgroundRemoval", true);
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

        bool includeImage = HostJsonArgs.GetBool(args, "includeImage", false);
        return HostJsonArgs.Ok(new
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
        string? path = HostJsonArgs.GetString(args, argName);
        if (!string.IsNullOrWhiteSpace(path))
        {
            session.Workspace.SetPartOverride(kind, path, requiresBackgroundRemoval);
        }
    }

    private string SaveDiagnosticOverlay(
        string projectDirectory,
        string fileName,
        SKBitmap cleanedCharacter,
        PartSplitBounds splitBounds,
        CharacterRigConfig rigConfig,
        SplitRigDiagnosticsResult diagnostics)
    {
        string outputPath = Path.Combine(projectDirectory, DiagnosticsFolderName, fileName);
        using SKBitmap overlay = _overlayRenderer.Render(
            cleanedCharacter,
            splitBounds,
            rigConfig,
            diagnostics);
        HostJsonArgs.WritePngAtomically(overlay, outputPath);
        return outputPath;
    }
}
