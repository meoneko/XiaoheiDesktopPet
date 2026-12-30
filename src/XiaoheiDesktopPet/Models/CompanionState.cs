namespace XiaoheiDesktopPet.Models;

public enum CompanionState
{
    Thinking,
    Coding,
    WaitingApproval,
    Done,
    Error,
    // Never stored: the session leaves.
    Ended
}
