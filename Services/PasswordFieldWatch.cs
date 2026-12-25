using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

// Every member is safe from any thread, and none waits on an app.
public sealed class PasswordFieldWatch
{
    // Longer than a check queued behind one into a hung app, whose calls are cut off after a second each.
    public static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(5);
    // How long an app gets to move focus after Tab or Enter before the field is asked again.
    public static readonly TimeSpan SettleDelay = TimeSpan.FromMilliseconds(200);
    private const int MaxRememberedFields = 64;
    private const int TabKey = 0x09;
    private const int EnterKey = 0x0D;

    private readonly object _gate = new();
    private readonly Queue<string> _passwordFields = new();
    private readonly IFocusSource _source;
    private readonly IForegroundAppSource _foreground;
    private readonly Func<AppList> _styleOnlyApps;
    private readonly TimeProvider _time;
    private FieldState _state;
    private nint _window;
    private nint _control;
    private int _generation;
    private long _askedAt;
    private long? _movingSince;
    private bool _isRunning;
    private bool _isPending;
    private bool _isHolding;
    private bool _keepsShield;

    public event Action? Changed;

    public PasswordFieldWatch(
        IFocusSource source, IForegroundAppSource foreground, Func<AppList> styleOnlyApps, TimeProvider time)
    {
        _source = source;
        _foreground = foreground;
        _styleOnlyApps = styleOnlyApps;
        _time = time;
    }

    public void Start()
    {
        lock (_gate)
        {
            _isRunning = true;
        }

        _source.Moved += Recheck;
        _source.Start();
        Recheck();
    }

    public void Stop()
    {
        lock (_gate)
        {
            _isRunning = false;
            _isPending = false;
            _movingSince = null;
            _generation++;
            _state = FieldState.Unchecked;
        }

        _source.Moved -= Recheck;
        _source.Stop();
    }

    public FieldState StateFor(nint window)
    {
        lock (_gate)
        {
            // Focus can be elsewhere before the event that says so has arrived.
            if (_isRunning && ((window != _window) || (_source.FocusedControl(window) != _control)))
            {
                Ask(window, isSameField: false);
            }

            return Current();
        }
    }

    public void Recheck() => AskAgain(isSameField: false);

    private void AskAgain(bool isSameField)
    {
        FieldState before;
        FieldState after;
        lock (_gate)
        {
            if (!_isRunning)
            {
                return;
            }

            before = Current();
            Ask(_foreground.Window, isSameField);
            after = Current();
        }

        Announce(before, after);
    }

    // Tab and Enter can move focus within one control, where only the app knows: nothing is trusted until asked again.
    public void KeyDown(int key)
    {
        FieldState before;
        FieldState after;
        lock (_gate)
        {
            if (!_isRunning || (key is not (TabKey or EnterKey)))
            {
                return;
            }

            before = Current();
            Invalidate();
            _movingSince = _askedAt;
            after = Current();
        }

        Announce(before, after);
    }

    public void Tick()
    {
        lock (_gate)
        {
            if ((_movingSince is not long since) || (_time.GetElapsedTime(since) < SettleDelay))
            {
                return;
            }
        }

        // No app has said that focus moved, so this is still taken for the same field.
        AskAgain(isSameField: true);
    }

    // Until the next answer, focus may not have left a password field at all, so its shield is held.
    private void Invalidate()
    {
        _isHolding = Current() == FieldState.Password;
        _keepsShield = false;
        _generation++;
        _askedAt = _time.GetTimestamp();
        _isPending = true;
        _state = FieldState.Unchecked;
    }

    private void Ask(nint window, bool isSameField)
    {
        nint control = _source.FocusedControl(window);
        isSameField &= (window == _window) && (control == _control);
        Invalidate();
        // A password field asked about again keeps its shield unless the app says it is something else now.
        _keepsShield = isSameField && _isHolding;
        _movingSince = null;
        _window = window;
        _control = control;
        bool styleOnly = _styleOnlyApps().Contains(_foreground.Describe(window).ProcessName);
        int generation = _generation;
        _source.Check(window, styleOnly, answer => Answered(generation, answer));
    }

    private void Answered(int generation, FieldAnswer answer)
    {
        FieldState before;
        FieldState after;
        lock (_gate)
        {
            // An answer about a field that no longer has focus says nothing about the one that does.
            if ((generation != _generation) || !_isPending)
            {
                return;
            }

            before = Current();
            _isPending = false;
            if (_time.GetElapsedTime(_askedAt) <= CheckLimit)
            {
                _state = Judge(answer);
            }

            if (_keepsShield && (_state == FieldState.Unchecked))
            {
                _state = FieldState.Password;
            }

            after = Current();
        }

        Announce(before, after);
    }

    private FieldState Current()
    {
        bool isHeld = _isPending && _isHolding && (_keepsShield || (_time.GetElapsedTime(_askedAt) <= CheckLimit));
        return isHeld ? FieldState.Password : _state;
    }

    // A field once seen as a password stays one: "show password" turns the same field into plain text.
    private FieldState Judge(FieldAnswer answer)
    {
        if ((answer.Field != null) && _passwordFields.Contains(answer.Field))
        {
            return FieldState.Password;
        }

        if (answer.IsPassword != true)
        {
            return answer.IsPassword == false ? FieldState.Plain : FieldState.Unchecked;
        }

        if (answer.Field != null)
        {
            _passwordFields.Enqueue(answer.Field);
            if (_passwordFields.Count > MaxRememberedFields)
            {
                _passwordFields.Dequeue();
            }
        }

        return FieldState.Password;
    }

    private void Announce(FieldState before, FieldState after)
    {
        if (before != after)
        {
            Changed?.Invoke();
        }
    }
}
