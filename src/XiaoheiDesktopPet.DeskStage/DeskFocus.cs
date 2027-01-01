namespace XiaoheiDesktopPet.DeskStage;

// Who gets the keyboard back when the stage has it and should not.
public static class DeskFocus
{
    // The app to remember, and whether to hand the keyboard to it now. The stage itself is never remembered, or a
    // return that failed once would keep the keyboard here for good.
    public static (nint Previous, bool GiveBack) Judge(nint front, nint stage, nint previous, bool isHeld)
    {
        if (front == stage)
        {
            return (previous, !isHeld);
        }

        return ((front != 0) ? front : previous, false);
    }
}
