using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using PointF = System.Drawing.PointF;

namespace XiaoheiDesktopPet.Input;

// The only way to the keyboard, the foreground app and its focused field, so Anti-Cheat Safe Mode shuts one door.
public sealed class InputWatch : IDisposable
{
    private readonly IKeyboardInput _keyboard;
    private readonly IForegroundAppSource _foreground;
    private readonly PasswordFieldWatch _fields;
    private readonly KeyFilter _filter = new();
    private readonly SettingsStore _settings;
    private readonly Action<Action> _postToUiThread;
    private readonly IMouseInput? _mouse;
    private nint _levelWindow;
    private bool _isDisposed;

    public bool IsRunning { get; private set; }
    public InputLevel Level { get; private set; }
    public string? ShieldReason { get; private set; }

    public event Action? ShieldChanged;
    public event Action? KeyTyped;
    public event Action? ForegroundChanged;

    // For the Desk Stage: nothing of these three is raised or read at Off or behind the Privacy Shield.
    public event Action<KeyStroke, InputLevel>? KeySeen;
    public event Action<MouseStroke>? MouseSeen;

    // The level changed, or releases may have been missed: what is held counts for nothing any more.
    public event Action? HeldForgotten;

    // The setting rather than IsRunning, so that nothing is read before the first start either.
    private bool MayNotRead => _isDisposed || _settings.Current.AntiCheatSafeMode;

    public InputWatch(
        IKeyboardInput keyboard,
        IForegroundAppSource foreground,
        IFocusSource focus,
        SettingsStore settings,
        TimeProvider time,
        Action<Action> postToUiThread,
        IMouseInput? mouse = null)
    {
        _mouse = mouse;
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
        if (_mouse != null)
        {
            _mouse.Stroked += OnMouseStroked;
        }

        ApplyKeyboardReaction();
        ApplyMouse();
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
            if (_mouse != null)
            {
                _mouse.Stroked -= OnMouseStroked;
                _mouse.Stop();
            }
        }

        _filter.Reset();
        Level = InputLevel.Off;
        HeldForgotten?.Invoke();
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
        _mouse?.Dispose();
    }

    public void Tick() => _fields.Tick();

    // For Windows lock and unlock: key releases on the lock screen never arrive.
    public void Reset()
    {
        _filter.Reset();
        HeldForgotten?.Invoke();
        _fields.Recheck();
        Refresh();
    }

    public PointF? ReadPointer() => (IsRunning && (Level < InputLevel.Off)) ? _mouse?.ReadPointer() : null;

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

        ApplyMouse();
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
        bool isChanged = (level != Level) || (window != _levelWindow);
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
        if (isChanged)
        {
            HeldForgotten?.Invoke();
        }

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

    // Only a Desk Stage has a use for the mouse, so without one it is not read.
    private void ApplyMouse()
    {
        if (!IsRunning)
        {
            return;
        }

        if (_settings.Current.HasDeskStage && _settings.Current.KeyboardReaction)
        {
            _mouse?.Start();
        }
        else
        {
            _mouse?.Stop();
        }
    }

    private void OnMouseStroked(MouseStroke stroke)
    {
        if (IsRunning && !MayNotRead && (Level < InputLevel.Off))
        {
            MouseSeen?.Invoke(stroke);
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

        if (level < InputLevel.Off)
        {
            KeySeen?.Invoke(stroke, level);
        }
    }
}
