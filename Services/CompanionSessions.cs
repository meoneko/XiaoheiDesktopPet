using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

// Lives in memory only, and only on the UI thread.
public sealed class CompanionSessions
{
    public const int Capacity = 32;

    private readonly List<CompanionSession> _sessions = new();

    public IReadOnlyList<CompanionSession> All => _sessions;

    public void Clear() => _sessions.Clear();

    public bool Apply(CompanionEvent received, double nowSeconds)
    {
        int index = _sessions.FindIndex(
            session => (session.Source == received.Source) && (session.SessionId == received.SessionId));
        if (received.State == CompanionState.Ended)
        {
            if (index < 0)
            {
                return false;
            }

            _sessions.RemoveAt(index);
            return true;
        }

        string project = received.Project;
        if ((index >= 0) && (project.Length == 0))
        {
            project = _sessions[index].Project;
        }

        var updated = new CompanionSession(received.Source, received.SessionId, received.State, project, nowSeconds);
        if (index >= 0)
        {
            _sessions[index] = updated;
            return true;
        }

        if ((_sessions.Count >= Capacity) && !TryMakeRoom())
        {
            return false;
        }

        _sessions.Add(updated);
        return true;
    }

    private bool TryMakeRoom()
    {
        CompanionSession? leaver = _sessions
            .Where(session => session.State != CompanionState.WaitingApproval)
            .OrderBy(session => session.State is not (CompanionState.Done or CompanionState.Error))
            .ThenBy(session => session.UpdatedSeconds)
            .FirstOrDefault();
        return (leaver != null) && _sessions.Remove(leaver);
    }
}
