using XiaoheiDesktopPet.Contracts;

namespace XiaoheiDesktopPet.Engine;

/// <summary>
/// Pure playback helpers that map movement walk phase and FPS metadata to walk-sheet frame indices
/// and optional per-frame eye socket coordinates.
/// </summary>
public static class WalkSheetPlayback
{
    private const double BaselineWalkFps = 12.0;
    private const double WalkPhaseToFrameFactor = 1.25;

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
