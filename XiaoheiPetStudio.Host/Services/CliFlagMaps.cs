using System;
using System.Collections.Generic;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Lookup maps translating CLI flag names to camelCase JSON argument keys matching MCP schemas.
/// </summary>
internal static class CliFlagMaps
{
    public static readonly IReadOnlyDictionary<string, string> DoubleFlags =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["--ear-bottom-y"] = "earBottomY",
            ["--head-bottom-y"] = "headBottomY",
            ["--left-ear-right-x"] = "leftEarRightX",
            ["--right-ear-left-x"] = "rightEarLeftX",
            ["--tail-split-x"] = "tailSplitX",
            ["--overlap"] = "jointOverlapRatio",
            ["--joint-overlap-ratio"] = "jointOverlapRatio",
            ["--feather"] = "jointFeatherRatio",
            ["--joint-feather-ratio"] = "jointFeatherRatio",
            ["--main-center-x"] = "mainCenterX",
            ["--neck-pivot-x"] = "neckPivotX",
            ["--neck-pivot-y"] = "neckPivotY",
            ["--tail-pivot-x"] = "tailPivotX",
            ["--tail-pivot-y"] = "tailPivotY",
            ["--ear-left-pivot-x"] = "earLeftPivotX",
            ["--ear-left-pivot-y"] = "earLeftPivotY",
            ["--ear-right-pivot-x"] = "earRightPivotX",
            ["--ear-right-pivot-y"] = "earRightPivotY",
            ["--main-left-eye-x"] = "mainLeftEyeX",
            ["--main-left-eye-y"] = "mainLeftEyeY",
            ["--main-right-eye-x"] = "mainRightEyeX",
            ["--main-right-eye-y"] = "mainRightEyeY",
            ["--main-eye-rx"] = "mainEyeRx",
            ["--main-eye-ry"] = "mainEyeRy",
            ["--mini-center-x"] = "miniCenterX",
            ["--mini-left-eye-x"] = "miniLeftEyeX",
            ["--mini-left-eye-y"] = "miniLeftEyeY",
            ["--mini-right-eye-x"] = "miniRightEyeX",
            ["--mini-right-eye-y"] = "miniRightEyeY",
            ["--mini-eye-rx"] = "miniEyeRx",
            ["--mini-eye-ry"] = "miniEyeRy",
            ["--duty-factor"] = "dutyFactor",
            ["--stride-x"] = "legStrideAmplitudeX",
            ["--lift-y"] = "legLiftAmplitudeY",
            ["--anchor-x"] = "anchorX",
            ["--anchor-y"] = "anchorY",
            ["--head-bob-x"] = "headBobAmplitudeX",
            ["--head-bob-y"] = "headBobAmplitudeY",
            ["--tail-sway-x"] = "tailSwayAmplitudeX",
            ["--tail-sway-y"] = "tailSwayAmplitudeY",
            ["--leg-sigma"] = "legInfluenceSigma",
            ["--tail-sigma"] = "tailInfluenceSigma",
            ["--head-sigma"] = "headInfluenceSigma",
            ["--head-x"] = "headX",
            ["--head-y"] = "headY",
            ["--tail-x"] = "tailX",
            ["--tail-y"] = "tailY",
            ["--fl-x"] = "frontLeftLegX",
            ["--fl-y"] = "frontLeftLegY",
            ["--fr-x"] = "frontRightLegX",
            ["--fr-y"] = "frontRightLegY",
            ["--bl-x"] = "backLeftLegX",
            ["--bl-y"] = "backLeftLegY",
            ["--br-x"] = "backRightLegX",
            ["--br-y"] = "backRightLegY",
            ["--fl-phase"] = "frontLeftPhaseOffset",
            ["--br-phase"] = "backRightPhaseOffset",
            ["--fr-phase"] = "frontRightPhaseOffset",
            ["--bl-phase"] = "backLeftPhaseOffset",
            ["--walk-left-eye-x"] = "walkLeftEyeX",
            ["--walk-left-eye-y"] = "walkLeftEyeY",
            ["--walk-right-eye-x"] = "walkRightEyeX",
            ["--walk-right-eye-y"] = "walkRightEyeY",
            ["--walk-eye-rx"] = "walkEyeRx",
            ["--walk-eye-ry"] = "walkEyeRy",
            ["--max-ghosting"] = "maxGhostingScore",
            ["--max-sharpness-drop"] = "maxEdgeSharpnessDrop",
            ["--max-occlusion"] = "maxOcclusionRatio",
            ["--foot-slide-weight"] = "footSlideWeight",
            ["--jerk-weight"] = "jerkWeight",
            ["--ldlj-weight"] = "ldljWeight",
            ["--contact-kink-weight"] = "contactKinkWeight",
            ["--anchor-jitter-weight"] = "bodyAnchorJitterWeight",
            ["--baseline-jitter-weight"] = "baselineJitterWeight",
            ["--loop-seam-weight"] = "loopSeamWeight",
            ["--flicker-weight"] = "flickerScoreWeight",
            ["--iou-weight"] = "maskIoUPenaltyWeight",
            ["--fidelity-weight"] = "fidelityPenaltyWeight",
            ["--min-motion-ratio"] = "minimumMotionRatio"
        };

    public static readonly IReadOnlyDictionary<string, string> IntFlags =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["--bg-tolerance"] = "backgroundColorTolerance",
            ["--anti-halo-passes"] = "antiHaloPasses",
            ["--anti-halo-tolerance"] = "antiHaloColorTolerance",
            ["--alpha-cutoff"] = "alphaCutoff",
            ["--crop-padding"] = "cropPaddingPixels",
            ["--max-width"] = "targetMaxWidth",
            ["--max-height"] = "targetMaxHeight",
            ["--grid-cols"] = "gridColumns",
            ["--grid-rows"] = "gridRows",
            ["--source-frames"] = "sourceFrames",
            ["--target-frames"] = "targetFrames",
            ["--seed"] = "seed",
            ["--lhs-samples"] = "lhsSamples",
            ["--generations"] = "generations",
            ["--population"] = "populationSize",
            ["--top-k"] = "topK",
            ["--timeout"] = "timeoutSeconds",
            ["--timeout-seconds"] = "timeoutSeconds"
        };

    public static readonly IReadOnlyDictionary<string, string> StringFlags =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["--mode"] = "mode",
            ["--style"] = "style",
            ["--preset"] = "style",
            ["--interpolator"] = "interpolator",
            ["--eyelid-color"] = "eyelidColorHex",
            ["--iris-color"] = "irisColorHex",
            ["--pupil-color"] = "pupilColorHex",
            ["--blush-color"] = "blushColorHex",
            ["--sclera-color"] = "scleraColorHex",
            ["--main-sleep-image"] = "mainSleepImagePath",
            ["--main-fly-image"] = "mainFlyImagePath",
            ["--mini-base-image"] = "miniBaseImagePath",
            ["--mini-sleep-image"] = "miniSleepImagePath",
            ["--mini-fly-image"] = "miniFlyImagePath",
            ["--mini-happy-image"] = "miniHappyImagePath",
            ["--code"] = "code"
        };
}
