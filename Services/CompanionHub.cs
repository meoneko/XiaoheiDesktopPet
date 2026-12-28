using System.IO;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

// Runs the server as the settings ask and hands what it receives to the UI thread. Everything public is for
// that thread.
public sealed class CompanionHub : IDisposable
{
    private const int MaxWaitingEvents = 256;

    private readonly string _dataRoot;
    private readonly Action<Action> _postToUiThread;
    private readonly Func<double> _elapsedSeconds;
    private readonly Queue<CompanionEvent> _waiting = new();
    private CompanionServer? _server;
    private CompanionBeacon? _beacon;
    private bool _isDrainPosted;
    private bool _isDisposed;

    public CompanionServerStatus Status { get; private set; }
    public int Port { get; private set; }
    public CompanionSessions Sessions { get; } = new();
    public CompanionStack Stack { get; }

    public event Action? Changed;

    public CompanionHub(string dataRoot, Action<Action> postToUiThread, Func<double> elapsedSeconds)
    {
        _dataRoot = dataRoot;
        _postToUiThread = postToUiThread;
        _elapsedSeconds = elapsedSeconds;
        Stack = new CompanionStack(elapsedSeconds);
    }

    // Called again with the same values, it retries a server that could not start.
    public void Apply(bool isEnabled, int port)
    {
        if (_isDisposed || (isEnabled && (port == Port) && (_server != null)))
        {
            return;
        }

        StopListening();
        Port = port;
        if (isEnabled)
        {
            Status = Listen(port);
        }
        else
        {
            Status = CompanionServerStatus.Off;
            Sessions.Clear();
        }

        Publish();
    }

    public void Expire()
    {
        if (Sessions.Expire(_elapsedSeconds()))
        {
            Publish();
        }
    }

    public void Dispose()
    {
        _isDisposed = true;
        StopListening();
    }

    private CompanionServerStatus Listen(int port)
    {
        if (CompanionToken.LoadOrCreate(_dataRoot) is not string token)
        {
            return CompanionServerStatus.TokenUnavailable;
        }

        CompanionServerStatus status =
            CompanionServer.Start(port, token, Receive, CompanionServer.BodyDeadline, out _server);
        if (_server == null)
        {
            return status;
        }

        try
        {
            _beacon = new CompanionBeacon(_dataRoot, port);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A server no relay can find is not running for any purpose.
            StopListening();
            return CompanionServerStatus.Failed;
        }

        return status;
    }

    private void StopListening()
    {
        _beacon?.Dispose();
        _beacon = null;
        _server?.Dispose();
        _server = null;
    }

    // One posted action however many events arrive, and only the newest are kept while the UI thread is busy.
    private void Receive(CompanionEvent received)
    {
        lock (_waiting)
        {
            if (_waiting.Count >= MaxWaitingEvents)
            {
                _waiting.Dequeue();
            }

            _waiting.Enqueue(received);
            if (_isDrainPosted)
            {
                return;
            }

            _isDrainPosted = true;
        }

        _postToUiThread(Drain);
    }

    private void Drain()
    {
        CompanionEvent[] events;
        lock (_waiting)
        {
            events = _waiting.ToArray();
            _waiting.Clear();
            _isDrainPosted = false;
        }

        if (_server == null)
        {
            return;
        }

        bool isChanged = false;
        foreach (CompanionEvent received in events)
        {
            isChanged |= Sessions.Apply(received, _elapsedSeconds());
        }

        if (isChanged)
        {
            Publish();
        }
    }

    private void Publish()
    {
        Stack.Update(Sessions.All);
        Changed?.Invoke();
    }
}
