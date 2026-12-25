using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.UI;

namespace XiaoheiDesktopPet.Services;

// The only way to the keyboard, the foreground app and its focused field, so Anti-Cheat Safe Mode shuts one door.
public sealed class InputWatch : IDisposable
{
    private readonly IKeyboardInput _keyboard;
    private readonly IForegroundAppSource _foreground;
    private readonly PasswordFieldWatch _fields;
    private readonly KeyFilter _filter = new();
    private readonly SettingsStore _settings;
    private readonly Action<Action> _postToUiThread;
    private nint _levelWindow;
    private bool _isDisposed;

    public bool IsRunning { get; private set; }
    public InputLevel Level { get; private set; }
    public string? ShieldReason { get; private set; }

    public event Action? ShieldChanged;
    public event Action? KeyTyped;
    public event Action? ForegroundChanged;

    // The setting rather than IsRunning, so that nothing is read before the first start either.
    private bool MayNotRead => _isDisposed || _settings.Current.AntiCheatSafeMode;

    public InputWatch(
        IKeyboardInput keyboard,
        IForegroundAppSource foreground,
        IFocusSource focus,
        SettingsStore settings,
        TimeProvider time,
        Action<Action> postToUiThread)
    {
        _keyboard = keyboard;
        _foreground = foreground;
        _fields = new PasswordFieldWatch(
            focus, foreground, () => settings.Current.PasswordStyleOnlyApps, time);
        _settings = settings;
        _postToUiThread = postToUiThread;
        Level = MayNotRead ? InputLevel.Off : InputLevel.Normal;
    }

    public void Start()
    {
        if (IsRunning || MayNotRead)
        {
            return;
        }

        IsRunning = true;
        _foreground.Changed += OnForegroundChanged;
        _foreground.Start();
        _fields.Changed += OnFieldChanged;
        _fields.Start();
        _keyboard.Stroked += OnStroked;
        ApplyKeyboardReaction();
        Refresh();
    }

    public void Stop()
    {
        if (IsRunning)
        {
            IsRunning = false;
            _foreground.Changed -= OnForegroundChanged;
            _foreground.Stop();
            _fields.Changed -= OnFieldChanged;
            _fields.Stop();
            _keyboard.Stroked -= OnStroked;
            _keyboard.Stop();
        }

        _filter.Reset();
        Level = InputLevel.Off;
        ShowShieldReason(null);
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _foreground.Changed -= OnForegroundChanged;
        _foreground.Dispose();
        _fields.Changed -= OnFieldChanged;
        if (IsRunning)
        {
            _fields.Stop();
        }

        IsRunning = false;
        _keyboard.Stroked -= OnStroked;
        _keyboard.Dispose();
    }

    public void Tick() => _fields.Tick();

    // For Windows lock and unlock: key releases on the lock screen never arrive.
    public void Reset()
    {
        _filter.Reset();
        _fields.Recheck();
        Refresh();
    }

    public void Apply(PetSettings previous, PetSettings current)
    {
        if (!current.PasswordStyleOnlyApps.Equals(previous.PasswordStyleOnlyApps))
        {
            _fields.Recheck();
        }

        if (current.KeyboardReaction != previous.KeyboardReaction)
        {
            ApplyKeyboardReaction();
        }

        Refresh();
    }

    public void Refresh()
    {
        if (MayNotRead)
        {
            return;
        }

        nint window = _foreground.Window;
        InputLevel level = LevelFor(window);
        if (level != Level)
        {
            // A field being checked again in the same window says nothing about the keys that are held, and
            // releasing them would count a held arrow key once for every field it passes.
            bool isSuppressing = (level >= InputLevel.Off) || (Level >= InputLevel.Off);
            if (isSuppressing || (window != _levelWindow))
            {
                _filter.Reset();
            }

            Level = level;
        }

        _levelWindow = window;
        ShowShieldReason(Level == InputLevel.Shield ? ShieldReasonFor(_foreground.Describe(_foreground.Window)) : null);
    }

    // Off removes the hook, so nothing is read at all.
    private void ApplyKeyboardReaction()
    {
        if (!IsRunning)
        {
            return;
        }

        if (_settings.Current.KeyboardReaction)
        {
            _keyboard.Start();
        }
        else
        {
            _keyboard.Stop();
            _filter.Reset();
        }
    }

    private InputLevel LevelFor(nint window)
        => InputPolicy.Decide(_settings.Current, _foreground.Describe(window), _fields.StateFor(window));

    private void ShowShieldReason(string? reason)
    {
        if (reason != ShieldReason)
        {
            ShieldReason = reason;
            ShieldChanged?.Invoke();
        }
    }

    private string ShieldReasonFor(ForegroundApp app)
    {
        if (_settings.Current.ManualShield)
        {
            return SettingLabels.ShieldByHand;
        }

        return _settings.Current.ProtectedApps.Contains(app.ProcessName)
            ? SettingLabels.ShieldByApp
            : SettingLabels.ShieldByPassword;
    }

    private void OnForegroundChanged()
    {
        _fields.Recheck();
        _postToUiThread(() =>
        {
            ForegroundChanged?.Invoke();
            Refresh();
        });
    }

    private void OnFieldChanged() => _postToUiThread(Refresh);

    // Still on the input's thread, so this is the level at the moment of the press.
    private void OnStroked(KeyStroke stroke)
    {
        if (MayNotRead)
        {
            return;
        }

        InputLevel atPress = InputLevel.Normal;
        if (stroke.IsDown)
        {
            atPress = LevelFor(stroke.Window);
            // After the level: this key still goes to the field that has focus now.
            _fields.KeyDown(stroke.Key);
        }

        _postToUiThread(() => ReactToKeyPress(stroke, atPress));
    }

    private void ReactToKeyPress(KeyStroke stroke, InputLevel atPress)
    {
        // Posted before the input stopped, and handled after it.
        if (!IsRunning)
        {
            return;
        }

        if (stroke.IsDown)
        {
            Refresh();
        }

        InputLevel level = (InputLevel)Math.Max((int)atPress, (int)Level);
        if (_filter.Press(stroke, level) != null)
        {
            KeyTyped?.Invoke();
        }
    }
}
