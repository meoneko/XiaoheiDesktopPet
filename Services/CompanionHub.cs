using System.IO;
using System.Threading;
using System.Threading.Tasks;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

// Runs the server as the settings ask and hands what it receives to the UI thread. Everything public is for
// that thread, but ShowAsync, which is for the server's.
public sealed class CompanionHub : IDisposable
{
    public const int MaxCuesWaiting = 8;
    private const int MaxWaitingEvents = 256;
    private static readonly TimeSpan DefaultShowDeadline = TimeSpan.FromSeconds(2);

    private readonly string _dataRoot;
    private readonly Action<Action> _postToUiThread;
    private readonly Func<double> _elapsedSeconds;
    private readonly Func<bool> _isPetHidden;
    private readonly TimeSpan _showDeadline;
    private int _cuesWaiting;
    private readonly Queue<CompanionEvent> _waiting = new();
    private CompanionServer? _server;
    private CompanionBeacon? _beacon;
    private bool _isDrainPosted;
    private bool _isDisposed;

    public CompanionServerStatus Status { get; private set; }
    public int Port { get; private set; }
    public CompanionSessions Sessions { get; } = new();
    public CompanionStack Stack { get; }
    public CompanionCues Cues { get; } = new();
    // A stage that is seen can still be unable to show a mood.
    public Func<bool> IsMoodHidden { get; init; } = () => false;

    public event Action? Changed;

    // Without a way to ask, the pet counts as hidden.
    public CompanionHub(
        string dataRoot,
        Action<Action> postToUiThread,
        Func<double> elapsedSeconds,
        Func<bool>? isPetHidden = null,
        TimeSpan? showDeadline = null)
    {
        _isPetHidden = isPetHidden ?? (() => true);
        _showDeadline = showDeadline ?? DefaultShowDeadline;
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
            Cues.Drop();
        }

        Publish();
    }

    // Posts the cue to the UI thread and waits there for whether it shows, without ever blocking that thread.
    public Task<CompanionCueOutcome> ShowAsync(CompanionCue cue)
    {
        if (Interlocked.Increment(ref _cuesWaiting) > MaxCuesWaiting)
        {
            Interlocked.Decrement(ref _cuesWaiting);
            return Task.FromResult(CompanionCueOutcome.Busy);
        }

        var pending = new PendingCue();
        _postToUiThread(() =>
        {
            Interlocked.Decrement(ref _cuesWaiting);
            pending.Answer(() => Show(cue));
        });
        return pending.WaitAsync(_showDeadline);
    }

    public void Expire()
    {
        double now = _elapsedSeconds();
        Cues.Expire(now);
        if (Sessions.Expire(now))
        {
            Publish();
        }
    }

    public void Dispose()
    {
        _isDisposed = true;
        StopListening();
    }

    private CompanionCueOutcome Show(CompanionCue cue)
    {
        if (_server == null)
        {
            return CompanionCueOutcome.Closing;
        }

        if (_isPetHidden())
        {
            Cues.Drop();
            return CompanionCueOutcome.Hidden;
        }

        if ((cue.Mood != null) && IsMoodHidden())
        {
            return CompanionCueOutcome.Hidden;
        }

        return Cues.Show(cue, _elapsedSeconds());
    }

    private CompanionServerStatus Listen(int port)
    {
        if (CompanionToken.LoadOrCreate(_dataRoot) is not string token)
        {
            return CompanionServerStatus.TokenUnavailable;
        }

        CompanionServerStatus status =
            CompanionServer.Start(port, token, Receive, ShowAsync, CompanionServer.BodyDeadline, out _server);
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
