using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

// Place 0 is the one nearest the cat.
public sealed class CompanionStack
{
    public const int Capacity = 4;
    public const double HighlightSeconds = 10;

    private readonly Func<double>? _elapsedSeconds;

    private readonly List<CompanionSession> _badges = new();
    private Dictionary<(string, string), CompanionState> _known = new();

    public IReadOnlyList<CompanionSession> Badges => _badges;

    public int HiddenCount { get; private set; }

    public CompanionStack(Func<double>? elapsedSeconds = null) => _elapsedSeconds = elapsedSeconds;

    // Worked out from the time of the change, so nothing old lights up when drawing resumes.
    public bool IsHighlighted(CompanionSession badge)
        => badge.CallsForUser && (_elapsedSeconds != null)
            && ((_elapsedSeconds() - badge.EnteredSeconds) < HighlightSeconds);

    public void Update(IReadOnlyList<CompanionSession> sessions)
    {
        List<CompanionSession> hidden = sessions.ToList();
        var places = new CompanionSession?[Capacity];
        for (int index = 0; index < _badges.Count; index++)
        {
            CompanionSession badge = _badges[index];
            places[index] = hidden.Find(badge.IsSameAs);
            hidden.RemoveAll(badge.IsSameAs);
        }

        foreach (CompanionSession session in hidden.Where(HasNews).OrderBy(session => session.UpdatedSeconds).ToList())
        {
            if (TryPlace(places, session))
            {
                hidden.Remove(session);
            }
        }

        var waitingFirst = new Queue<CompanionSession>(hidden
            .OrderByDescending(session => session.State == CompanionState.WaitingApproval)
            .ThenByDescending(session => session.UpdatedSeconds));
        for (int index = 0; index < Capacity; index++)
        {
            if ((places[index] == null) && waitingFirst.TryDequeue(out CompanionSession? next))
            {
                places[index] = next;
            }
        }

        _badges.Clear();
        _badges.AddRange(places.OfType<CompanionSession>());
        // Only a stack that cannot make room says how many it leaves out.
        bool isFullOfWaiting = (_badges.Count == Capacity)
            && _badges.TrueForAll(badge => badge.State == CompanionState.WaitingApproval);
        HiddenCount = isFullOfWaiting ? sessions.Count - Capacity : 0;
        _known = sessions.ToDictionary(session => (session.Source, session.SessionId), session => session.State);
    }

    // A new session, one that asks for the user, or one that has just finished. Plain progress of a session that was
    // pushed out does not bring it back, or sessions working side by side would take each other's place all day.
    private bool HasNews(CompanionSession session)
    {
        if ((session.State == CompanionState.WaitingApproval)
            || !_known.TryGetValue((session.Source, session.SessionId), out CompanionState before))
        {
            return true;
        }

        return (session.State != before) && (session.State is CompanionState.Done or CompanionState.Error);
    }

    private static bool TryPlace(CompanionSession?[] places, CompanionSession session)
    {
        int index = Array.IndexOf(places, null);
        if (index < 0)
        {
            CompanionSession? leaver = CompanionSessions.ChooseLeaver(places.OfType<CompanionSession>());
            if (leaver == null)
            {
                return false;
            }

            index = Array.IndexOf(places, leaver);
        }

        places[index] = session;
        return true;
    }
}
