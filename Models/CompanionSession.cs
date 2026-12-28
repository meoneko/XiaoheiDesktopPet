namespace XiaoheiDesktopPet.Models;

public sealed record CompanionSession(
    string Source, string SessionId, CompanionState State, string Project, double UpdatedSeconds);
