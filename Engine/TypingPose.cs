using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Engine;

public sealed class TypingPose
{
    // The keyboard does not come back between two words of the user's own typing.
    private const double UserPauseSeconds = 2;
    // Faster than this, the cat is drawn walking.
    public const double SlidingSpeed = 12;

    private double _pauseLeft;

    public void Step(PetWorld world, bool isAgentCoding, double dt)
    {
        PetEntity cat = world.MainCat;
        _pauseLeft = cat.TypingBounceTimer > 0 ? UserPauseSeconds : Math.Max(0, _pauseLeft - dt);
        bool isTyping = isAgentCoding && (_pauseLeft <= 0) && !world.IsEyeCovered && IsFree(world, cat);
        cat.TypingPoseSeconds = isTyping ? cat.TypingPoseSeconds + dt : 0;
    }

    private static bool IsFree(PetWorld world, PetEntity cat)
    {
        bool isInGame = (world.CurrentFormation == FormationMode.BowlingGame) || world.SlingshotModeArmed
            || world.IsSlingshotAiming;
        return !isInGame && (cat.State == PetState.Idle) && (world.ActivePet != cat)
            && (Math.Abs(cat.Vx) <= SlidingSpeed) && (cat.SurprisedTimer <= 0);
    }
}
