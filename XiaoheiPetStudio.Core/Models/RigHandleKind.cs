namespace XiaoheiPetStudio.Models;

/// <summary>
/// Identifies an interactive draggable handle on the SkiaSharp rigging canvas.
/// </summary>
public enum RigHandleKind
{
    None,
    SplitHeadBottomY,
    SplitEarBottomY,
    SplitLeftEarRightX,
    SplitRightEarLeftX,
    SplitTailX,
    MainCenterX,
    NeckPivot,
    TailPivot,
    EarLeftPivot,
    EarRightPivot,
    MainLeftEyeCenter,
    MainRightEyeCenter,
    MainLeftEyeRadius,
    MainRightEyeRadius
}
