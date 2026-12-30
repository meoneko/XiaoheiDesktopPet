using XiaoheiDesktopPet.Connectors;

namespace XiaoheiDesktopPet.Companion;

// Lives in memory only, and only on the UI thread.
public sealed class CompanionSessions
{
    public const int Capacity = 32;

    private const double ActiveSeconds = 180;
    // Antigravity runs no hook at all when the user cancels a turn.
    private const double AntigravityActiveSeconds = 60;
    private const double DoneSeconds = 6.5;
    private const double ErrorSeconds = 8.5;
    private const double WaitingSeconds = 30 * 60;
    // Tools called together start within this time of the first one's request.
    private const double ParallelStartSeconds = 3;

    private readonly List<CompanionSession> _sessions = new();

    public IReadOnlyList<CompanionSession> All => _sessions;

    public bool IsAnyCoding => _sessions.Exists(static session => session.State == CompanionState.Coding);

    // A new session, or one whose state changed. Raised per event, however many the UI thread takes at once.
    public event Action<CompanionSession>? Entered;

    public void Clear() => _sessions.Clear();

    public bool Apply(CompanionEvent received, double nowSeconds)
    {
        int index = _sessions.FindIndex(session => session.IsFrom(received.Source, received.SessionId));
        if (received.State == CompanionState.Ended)
        {
            if (index < 0)
            {
                return false;
            }

            _sessions.RemoveAt(index);
            return true;
        }

        // Later starts may follow a refusal, which reports nothing of its own.
        if (received.IsToolStart
            && (index >= 0)
            && (_sessions[index].State == CompanionState.WaitingApproval)
            && ((nowSeconds - _sessions[index].EnteredSeconds) < ParallelStartSeconds))
        {
            return false;
        }

        string project = received.Project;
        if ((index >= 0) && (project.Length == 0))
        {
            project = _sessions[index].Project;
        }

        var updated = new CompanionSession(received.Source, received.SessionId, received.State, project, nowSeconds);
        if (index >= 0)
        {
            bool isNewState = _sessions[index].State != updated.State;
            if (!isNewState)
            {
                updated = updated with { EnteredSeconds = _sessions[index].EnteredSeconds };
            }

            _sessions[index] = updated;
            if (isNewState)
            {
                Entered?.Invoke(updated);
            }

            return true;
        }

        if ((_sessions.Count >= Capacity) && !TryMakeRoom())
        {
            return false;
        }

        _sessions.Add(updated);
        Entered?.Invoke(updated);
        return true;
    }

    // Asked every frame, so it allocates nothing.
    public bool Expire(double nowSeconds)
    {
        bool isAnyGone = false;
        for (int index = _sessions.Count - 1; index >= 0; index--)
        {
            if ((nowSeconds - _sessions[index].UpdatedSeconds) >= LifetimeOf(_sessions[index]))
            {
                _sessions.RemoveAt(index);
                isAnyGone = true;
            }
        }

        return isAnyGone;
    }

    public static CompanionSession? ChooseLeaver(IEnumerable<CompanionSession> sessions)
    {
        return sessions
            .Where(session => session.State != CompanionState.WaitingApproval)
            .OrderBy(session => session.State is not (CompanionState.Done or CompanionState.Error))
            .ThenBy(session => session.UpdatedSeconds)
            .FirstOrDefault();
    }

    private bool TryMakeRoom()
    {
        CompanionSession? leaver = ChooseLeaver(_sessions);
        return (leaver != null) && _sessions.Remove(leaver);
    }

    private static double LifetimeOf(CompanionSession session)
    {
        return session.State switch
        {
            CompanionState.Done => DoneSeconds,
            CompanionState.Error => ErrorSeconds,
            CompanionState.WaitingApproval => WaitingSeconds,
            _ when session.Source == AntigravityPayload.Source => AntigravityActiveSeconds,
            _ => ActiveSeconds
        };
    }
}
