namespace XiaoheiDesktopPet.Companion;

public sealed record CompanionSession(
    string Source, string SessionId, CompanionState State, string Project, double UpdatedSeconds)
{
    // When it came into its state: an event that repeats the state moves only UpdatedSeconds.
    public double EnteredSeconds { get; init; } = UpdatedSeconds;

    public bool CallsForUser
        => State is CompanionState.WaitingApproval or CompanionState.Done or CompanionState.Error;

    public bool IsSameAs(CompanionSession other) => IsFrom(other.Source, other.SessionId);

    public bool IsFrom(string source, string sessionId) => (Source == source) && (SessionId == sessionId);
}
