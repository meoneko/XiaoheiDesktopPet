namespace XiaoheiDesktopPet.Companion;

public sealed record CompanionEvent(
    string Source, string SessionId, CompanionState State, string Project, bool IsToolStart = false);
