namespace XiaoheiDesktopPet.Models;

public sealed record CompanionSession(
    string Source, string SessionId, CompanionState State, string Project, double UpdatedSeconds)
{
    public bool IsSameAs(CompanionSession other) => IsFrom(other.Source, other.SessionId);

    public bool IsFrom(string source, string sessionId) => (Source == source) && (SessionId == sessionId);
}
