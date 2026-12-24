using XiaoheiDesktopPet.Contracts;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Engine;

/// <summary>
/// Pure playback helpers that map movement walk phase, physical walk distance, and FPS metadata
/// to walk-sheet frame indices, scale-invariant natural speeds, render-side tilt, and eye sockets.
/// </summary>
public static class WalkSheetPlayback
{
    public const double MainCatWalkHeightRatio = 2.28;
    public const double DefaultLegacyWalkTiltDegrees = 4.5;
    public const double MinCadenceMultiplier = 0.6;
    public const double MaxCadenceMultiplier = 1.6;

    private const double BaselineWalkFps = 12.0;
    private const double WalkPhaseToFrameFactor = 1.25;
    private const double MinVisualScale = 0.01;
    private const double Epsilon = 1e-6;

    public static int SelectFrameIndex(double walkPhase, int frameCount, int fps)
    {
        if (frameCount <= 0)
        {
            return 0;
        }

        double effectiveFps = fps > 0 ? fps : BaselineWalkFps;
        double scaledPhase = walkPhase * WalkPhaseToFrameFactor * (effectiveFps / BaselineWalkFps);
        int rawIndex = (int)Math.Floor(scaledPhase);
        return ((rawIndex % frameCount) + frameCount) % frameCount;
    }

    public static double ComputeRenderedWidth(WalkSheetConfig config, double baseRadius, double visualScale = 1.0)
    {
        ArgumentNullException.ThrowIfNull(config);

        double aspect = (config.FrameWidth > 0) && (config.FrameHeight > 0)
            ? config.FrameWidth / (double)config.FrameHeight
            : 1.0;
        double baseHeight = baseRadius * MainCatWalkHeightRatio;
        return baseHeight * aspect * Math.Max(MinVisualScale, visualScale);
    }

    public static double ComputeNaturalWalkSpeed(WalkSheetConfig? config, double baseRadius, double visualScale)
    {
        if ((config == null)
            || (config.StrideWidthRatio is not > 0.0)
            || (config.FrameCount <= 0))
        {
            return 0.0;
        }

        double effectiveFps = config.Fps > 0 ? config.Fps : BaselineWalkFps;
        double renderedWidth = ComputeRenderedWidth(config, baseRadius, visualScale: 1.0);
        return (config.StrideWidthRatio.Value * renderedWidth * Math.Max(MinVisualScale, visualScale) * effectiveFps)
            / config.FrameCount;
    }

    public static double AdvanceCycleProgress(
        double currentProgress,
        double distanceMoved,
        WalkSheetConfig config,
        double baseRadius,
        double visualScale,
        double dt)
    {
        ArgumentNullException.ThrowIfNull(config);

        if ((config.FrameCount <= 0)
            || (config.StrideWidthRatio is not > 0.0)
            || (dt <= 0.0)
            || (distanceMoved <= 0.0))
        {
            return currentProgress;
        }

        double effectiveFps = config.Fps > 0 ? config.Fps : BaselineWalkFps;
        double strideWidth = config.StrideWidthRatio.Value * ComputeRenderedWidth(config, baseRadius, visualScale);
        if (strideWidth <= Epsilon)
        {
            return currentProgress;
        }

        double rawFrames = (distanceMoved / strideWidth) * config.FrameCount;
        double minFrames = MinCadenceMultiplier * effectiveFps * dt;
        double maxFrames = MaxCadenceMultiplier * effectiveFps * dt;
        double clampedFrames = Math.Clamp(rawFrames, minFrames, maxFrames);
        return currentProgress + (clampedFrames / config.FrameCount);
    }

    public static int SelectFrameIndexFromCycleProgress(double cycleProgress, int frameCount)
    {
        if (frameCount <= 0)
        {
            return 0;
        }

        int rawIndex = (int)Math.Floor(cycleProgress * frameCount);
        return ((rawIndex % frameCount) + frameCount) % frameCount;
    }

    public static double ComputeRenderWalkTiltDegrees(PetEntity pet, CharacterSpritePack? pack)
    {
        ArgumentNullException.ThrowIfNull(pet);

        if (pet.State != PetState.Walking)
        {
            return 0.0;
        }

        double tiltAmplitude;
        if ((pet.Kind == PetKind.MainCat) && (pack?.WalkSheetFrames.Count > 0))
        {
            // Newly baked walk sheets emit walkTiltDegrees = 0.0; legacy packs omit it (null) and keep 4.5°.
            tiltAmplitude = pack.Animation?.WalkSheet?.WalkTiltDegrees ?? DefaultLegacyWalkTiltDegrees;
        }
        else
        {
            tiltAmplitude = DefaultLegacyWalkTiltDegrees;
        }

        if (Math.Abs(tiltAmplitude) < Epsilon)
        {
            return 0.0;
        }

        return Math.Sin(pet.WalkPhase) * tiltAmplitude;
    }

    public static bool TryGetFrameEyeSocket(
        WalkSheetConfig? config,
        int frameIndex,
        out WalkFrameEyeSocket? eyeSocket)
    {
        if ((config == null)
            || !config.EyeTrackingInWalk
            || (config.FrameEyes == null)
            || (frameIndex < 0)
            || (frameIndex >= config.FrameEyes.Count))
        {
            eyeSocket = null;
            return false;
        }

        eyeSocket = config.FrameEyes[frameIndex];
        return eyeSocket != null;
    }
}
