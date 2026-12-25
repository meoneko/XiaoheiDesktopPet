using System.IO;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.UI;

namespace XiaoheiDesktopPet.Services;

public sealed class RuntimeCoordinator
{
    private const double ProgressTickIntervalSeconds = 1;
    private const double LongestStepSeconds = 0.017;
    private const double LongestCatchUpSeconds = 0.1;
    private const double ShieldTextLift = 22;
    private static readonly Color ShieldTextColor = Color.FromRgb(115, 92, 200);

    private readonly IKeyboardInput _keyboard;
    private readonly IForegroundAppSource _foreground;
    private readonly PasswordFieldWatch _fields;
    private readonly KeyFilter _filter = new();
    private readonly GameGuard _guard;
    private readonly IFrameClock _clock;
    private readonly ICharacterPackWatcher _packWatcher;
    private readonly Action<Action> _postToUiThread;
    private readonly Action _shutdownApplication;
    private readonly Func<RuntimeCoordinator, IDesktopStage>? _createStage;
    private readonly Func<RuntimeCoordinator, ITrayIcon> _createTrayIcon;
    private readonly Func<RuntimeCoordinator, ISettingsWindow> _createSettingsWindow;
    private readonly PetStudioLauncher _studioLauncher = new();

    private IDesktopStage? _stage;
    private ITrayIcon? _trayIcon;
    private ISettingsWindow? _settingsWindow;
    private double _lastFrameSeconds;
    private double _lastProgressTickSeconds;
    private string? _shieldReason;
    private nint _levelWindow;
    private bool _isInputStarted;
    private bool _isStopped;

    public PetWorld World { get; }
    public SettingsStore Settings { get; }
    public ProgressStore Progress { get; }
    public TypingProgress Typing { get; }
    public StageMode StageMode { get; } = StageMode.DesktopOnly;
    public InputLevel InputLevel { get; private set; }

    public event Action? SkinsChanged;

    public RuntimeCoordinator(
        IKeyboardInput keyboard,
        IForegroundAppSource foreground,
        IFocusSource focus,
        IFrameClock clock,
        ICharacterPackWatcher packWatcher,
        SettingsStore settings,
        ProgressStore progress,
        TimeProvider time,
        SoundSynthesizer sound,
        Action<Action> postToUiThread,
        Action shutdownApplication,
        Func<RuntimeCoordinator, IDesktopStage>? createStage,
        Func<RuntimeCoordinator, ITrayIcon> createTrayIcon,
        Func<RuntimeCoordinator, ISettingsWindow> createSettingsWindow)
    {
        _keyboard = keyboard;
        _foreground = foreground;
        _fields = new PasswordFieldWatch(
            focus, foreground, () => settings.Current.PasswordStyleOnlyApps, time);
        _guard = new GameGuard(foreground, () => settings.Current.GameGuard);
        _clock = clock;
        _packWatcher = packWatcher;
        _postToUiThread = postToUiThread;
        _shutdownApplication = shutdownApplication;
        _createStage = createStage;
        _createTrayIcon = createTrayIcon;
        _createSettingsWindow = createSettingsWindow;

        Settings = settings;
        Progress = progress;
        Typing = new TypingProgress(progress, time);
        World = new PetWorld(settings.Current.MiniCount)
        {
            CurrentSkinIndex = SkinIndexOf(settings.Current.SkinId),
            Sound = sound
        };
        World.Sound.Apply(settings.Current);
        RefreshInputLevel();
        // Subscribed before any stage or menu, so they redraw from an already updated world.
        settings.Changed += OnSettingsChanged;
    }

    public void Start()
    {
        StopOnFailure(() =>
        {
            _stage = _createStage?.Invoke(this);
            _settingsWindow = _createSettingsWindow(this);
            _trayIcon = _createTrayIcon(this);
            _trayIcon.ShowShield(_shieldReason);
            ShowLoadNotices(_trayIcon);
            if (_stage == null)
            {
                StartServices();
            }
            else
            {
                // The keyboard hook must wait for the first layout, or Windows can drop it while the UI thread is busy.
                _stage.Open(() => StopOnFailure(StartServices));
            }
        });
    }

    public void Stop()
    {
        if (_isStopped)
        {
            return;
        }

        _isStopped = true;
        Settings.Changed -= OnSettingsChanged;
        Settings.Dispose();
        Typing.Save();
        Progress.Dispose();
        _clock.Dispose();
        _packWatcher.AvailablePacksChanged -= OnAvailablePacksChanged;
        _packWatcher.ActivePackReloaded -= OnActivePackReloaded;
        _packWatcher.StopWatching();
        _foreground.Changed -= OnForegroundChanged;
        _guard.Stop();
        if (_stage != null)
        {
            _stage.OrderDisturbed -= RefreshGuard;
        }

        _foreground.Dispose();
        _fields.Changed -= OnFieldChanged;
        _fields.Stop();
        _keyboard.Stroked -= OnStroked;
        _keyboard.Dispose();
        World.Sound.Dispose();
        _settingsWindow?.Close();
        _trayIcon?.Dispose();
        _stage?.Close();
    }

    public void Exit()
    {
        _postToUiThread(() =>
        {
            if (_isStopped)
            {
                return;
            }

            Stop();
            _shutdownApplication();
        });
    }

    public void ToggleStageVisibility()
    {
        _postToUiThread(() =>
        {
            if (_isStopped || (_stage == null))
            {
                return;
            }

            if (_stage.IsVisible)
            {
                _stage.Hide();
            }
            else
            {
                _stage.Show();
                RefreshGuard();
            }
        });
    }

    public void OpenSettings()
    {
        _postToUiThread(() =>
        {
            if (!_isStopped)
            {
                _settingsWindow?.Open();
            }
        });
    }

    public void BringForward()
    {
        _postToUiThread(() =>
        {
            if (_isStopped)
            {
                return;
            }

            _stage?.Show();
            RefreshGuard();
            World.SpawnFloatingText(
                World.MainCat.X, World.MainCat.HeadTopY - 22, "Mình đang ở đây!", Color.FromRgb(56, 132, 198));
        });
    }

    // For Windows lock and unlock: key releases on the lock screen never arrive.
    public void ResetInput()
    {
        _postToUiThread(() =>
        {
            _filter.Reset();
            _fields.Recheck();
            RefreshInputLevel();
        });
    }

    public void LaunchPetStudio()
    {
        string activePackDir = Path.Combine(
            SpritePackLoader.Manager.CharactersRootDirectory,
            World.CurrentSkin.Id);
        StudioLaunchResult result = _studioLauncher.Launch(activePackDir);
        string message = result.Succeeded
            ? "Đang mở XiaoheiPetStudio..."
            : (result.ErrorMessage ?? "Không thể mở XiaoheiPetStudio.");
        Color color = result.Succeeded ? Color.FromRgb(56, 132, 198) : Color.FromRgb(198, 64, 82);
        World.SpawnFloatingText(World.MainCat.X, World.MainCat.HeadTopY - 22, message, color);
    }

    private void OnSettingsChanged(PetSettings previous, PetSettings current)
    {
        if (current.SkinId != previous.SkinId)
        {
            World.SelectSkin(SkinIndexOf(current.SkinId));
        }

        if (current.MiniCount != previous.MiniCount)
        {
            World.SetMiniBlobCount(current.MiniCount);
        }

        World.Sound.Apply(current);
        if (current.GameGuard != previous.GameGuard)
        {
            RefreshGuard();
        }

        if (!current.PasswordStyleOnlyApps.Equals(previous.PasswordStyleOnlyApps))
        {
            _fields.Recheck();
        }

        if (current.KeyboardReaction != previous.KeyboardReaction)
        {
            ApplyKeyboardReaction();
        }

        RefreshInputLevel();
    }

    // Off removes the hook, so nothing is read at all.
    private void ApplyKeyboardReaction()
    {
        if (!_isInputStarted)
        {
            return;
        }

        if (Settings.Current.KeyboardReaction)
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
        => InputPolicy.Decide(Settings.Current, _foreground.Describe(window), _fields.StateFor(window));

    private void RefreshInputLevel()
    {
        if (_isStopped)
        {
            return;
        }

        nint window = _foreground.Window;
        InputLevel level = LevelFor(window);
        if (level != InputLevel)
        {
            // A field being checked again in the same window says nothing about the keys that are held, and
            // releasing them would count a held arrow key once for every field it passes.
            bool isSuppressing = (level >= InputLevel.Off) || (InputLevel >= InputLevel.Off);
            if (isSuppressing || (window != _levelWindow))
            {
                _filter.Reset();
            }

            InputLevel = level;
        }

        _levelWindow = window;
        ShowShield();
    }

    private void ShowShield()
    {
        string? reason = null;
        if (InputLevel == InputLevel.Shield)
        {
            reason = ShieldReasonFor(_foreground.Describe(_foreground.Window));
        }

        World.IsEyeCovered = reason != null;
        if (reason == _shieldReason)
        {
            return;
        }

        _shieldReason = reason;
        _trayIcon?.ShowShield(reason);
        if ((reason != null) && _isInputStarted)
        {
            World.SpawnFloatingText(World.MainCat.X, World.MainCat.HeadTopY - ShieldTextLift, reason, ShieldTextColor);
        }
    }

    private string ShieldReasonFor(ForegroundApp app)
    {
        if (Settings.Current.ManualShield)
        {
            return SettingLabels.ShieldByHand;
        }

        return Settings.Current.ProtectedApps.Contains(app.ProcessName)
            ? SettingLabels.ShieldByApp
            : SettingLabels.ShieldByPassword;
    }

    // A skin that is gone shows the default; the saved id is kept, so it returns with its pack.
    private static int SkinIndexOf(string skinId)
    {
        IReadOnlyList<PetSkin> skins = SpritePackLoader.Skins;
        for (int index = 0; index < skins.Count; index++)
        {
            if (string.Equals(skins[index].Id, skinId, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return 0;
    }

    // One balloon, because a second one can replace the first before it is read.
    private void ShowLoadNotices(ITrayIcon trayIcon)
    {
        string?[] notices =
        {
            SettingLabels.LoadNotice(Settings.LoadOutcome),
            SettingLabels.ProgressLoadNotice(Progress.LoadOutcome)
        };
        string text = string.Join("\n", notices.OfType<string>());
        if (text.Length > 0)
        {
            trayIcon.ShowNotice(text);
        }
    }

    private void StopOnFailure(Action step)
    {
        try
        {
            step();
        }
        catch
        {
            Stop();
            throw;
        }
    }

    private void StartServices()
    {
        if (_isStopped)
        {
            return;
        }

        _isInputStarted = true;
        _foreground.Changed += OnForegroundChanged;
        _foreground.Start();
        _fields.Changed += OnFieldChanged;
        _fields.Start();
        _keyboard.Stroked += OnStroked;
        ApplyKeyboardReaction();
        RefreshInputLevel();
        _packWatcher.AvailablePacksChanged += OnAvailablePacksChanged;
        _packWatcher.ActivePackReloaded += OnActivePackReloaded;
        _packWatcher.StartWatching();

        _lastFrameSeconds = _clock.ElapsedSeconds;
        if (_stage != null)
        {
            _stage.OrderDisturbed += RefreshGuard;
        }

        _guard.Start(_stage, _lastFrameSeconds);
        _clock.Start(OnFrame);
    }

    private void OnFrame()
    {
        _fields.Tick();
        double now = _clock.ElapsedSeconds;
        if (now - _lastProgressTickSeconds >= ProgressTickIntervalSeconds)
        {
            _lastProgressTickSeconds = now;
            Typing.Tick();
            // A Store app may not be attached to its window yet when the foreground event arrives.
            RefreshInputLevel();
        }

        _guard.Tick(now);
        if ((_stage is { IsVisible: false }) || !_guard.IsFrameDue(now))
        {
            return;
        }

        double dt = now - _lastFrameSeconds;
        _lastFrameSeconds = now;
        if (dt <= 0)
        {
            return;
        }

        // With no stage the world still advances, otherwise its key throttle would swallow every press.
        if (_stage == null)
        {
            Advance(dt);
            return;
        }

        Point cursor = _stage.CursorPosition;
        World.CursorPos = cursor;
        _stage.HandlePolledInput(cursor);
        Advance(dt);
        if (!_guard.IsStageCovered)
        {
            _stage.Redraw();
        }
    }

    // Stepped as at 60 FPS, so drawing less often changes neither the speed nor the damping of anything.
    private void Advance(double seconds)
    {
        double elapsed = Math.Min(seconds, LongestCatchUpSeconds);
        int steps = (int)Math.Ceiling(elapsed / LongestStepSeconds);
        for (int step = 0; step < steps; step++)
        {
            World.Step(elapsed / steps);
        }
    }

    private void RefreshGuard() => _guard.Refresh(_clock.ElapsedSeconds);

    private void OnForegroundChanged()
    {
        _fields.Recheck();
        _postToUiThread(() =>
        {
            RefreshGuard();
            RefreshInputLevel();
        });
    }

    private void OnFieldChanged()
    {
        _postToUiThread(RefreshInputLevel);
    }

    // Still on the input's thread, so this is the level at the moment of the press.
    private void OnStroked(KeyStroke stroke)
    {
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
        if (_isStopped)
        {
            return;
        }

        if (stroke.IsDown)
        {
            RefreshInputLevel();
        }

        InputLevel level = (InputLevel)Math.Max((int)atPress, (int)InputLevel);
        if (_filter.Press(stroke, level) == null)
        {
            return;
        }

        // Counted here, because the world drops presses that come too close together.
        Typing.CountKey();
        World.OnGlobalKeyPressed();
    }

    private void OnAvailablePacksChanged(object? sender, EventArgs e)
    {
        _postToUiThread(() =>
        {
            SpritePackLoader.RefreshSkins();
            World.CurrentSkinIndex = SkinIndexOf(Settings.Current.SkinId);
            SkinsChanged?.Invoke();
        });
    }

    private void OnActivePackReloaded(object? sender, CharacterPackReloadedEventArgs e)
    {
        _postToUiThread(() => _stage?.Redraw());
    }
}
