using System.IO;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.UI;

namespace XiaoheiDesktopPet.Services;

public sealed class RuntimeCoordinator
{
    private const double KeepOnTopIntervalSeconds = 0.15;
    private const double ProgressTickIntervalSeconds = 1;

    private readonly IKeyboardInput _keyboard;
    private readonly IFrameClock _clock;
    private readonly ICharacterPackWatcher _packWatcher;
    private readonly Action<Action> _postToUiThread;
    private readonly Action _shutdownApplication;
    private readonly Func<RuntimeCoordinator, IDesktopStage>? _createStage;
    private readonly Func<RuntimeCoordinator, ITrayIcon> _createTrayIcon;
    private readonly Func<RuntimeCoordinator, ISettingsWindow> _createSettingsWindow;
    private readonly PetStudioLauncher _studioLauncher = new();
    // Cached, so a key press allocates no new delegate inside the keyboard hook callback.
    private readonly Action _reactToKeyPress;

    private IDesktopStage? _stage;
    private ITrayIcon? _trayIcon;
    private ISettingsWindow? _settingsWindow;
    private double _lastFrameSeconds;
    private double _lastKeepOnTopSeconds;
    private double _lastProgressTickSeconds;
    private bool _isStopped;

    public PetWorld World { get; }
    public SettingsStore Settings { get; }
    public ProgressStore Progress { get; }
    public TypingProgress Typing { get; }
    public StageMode StageMode { get; } = StageMode.DesktopOnly;

    public event Action? SkinsChanged;

    public RuntimeCoordinator(
        IKeyboardInput keyboard,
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
        ApplyInputAndSound(settings.Current);
        _reactToKeyPress = ReactToKeyPress;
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
        _keyboard.KeyPressed -= OnKeyPressed;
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
            World.SpawnFloatingText(
                World.MainCat.X, World.MainCat.HeadTopY - 22, "Mình đang ở đây!", Color.FromRgb(56, 132, 198));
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

        ApplyInputAndSound(current);
    }

    private void ApplyInputAndSound(PetSettings settings)
    {
        _keyboard.IsEnabled = settings.KeyboardReaction;
        World.Sound.Apply(settings);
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

        _keyboard.KeyPressed += OnKeyPressed;
        _keyboard.Start();
        _packWatcher.AvailablePacksChanged += OnAvailablePacksChanged;
        _packWatcher.ActivePackReloaded += OnActivePackReloaded;
        _packWatcher.StartWatching();

        _lastFrameSeconds = _clock.ElapsedSeconds;
        _lastKeepOnTopSeconds = _lastFrameSeconds;
        _clock.Start(OnFrame);
    }

    private void OnFrame()
    {
        double now = _clock.ElapsedSeconds;
        if (now - _lastProgressTickSeconds >= ProgressTickIntervalSeconds)
        {
            _lastProgressTickSeconds = now;
            Typing.Tick();
        }

        if (_stage is { IsVisible: false })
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
            World.Step(dt);
            return;
        }

        // Keep pet at the outermost topmost layer (above all apps & Taskbar),
        // automatically yielding right underneath any open taskbar/tray popup menu.
        if (now - _lastKeepOnTopSeconds > KeepOnTopIntervalSeconds)
        {
            _lastKeepOnTopSeconds = now;
            _stage.KeepOnTop();
        }

        Point cursor = _stage.CursorPosition;
        World.CursorPos = cursor;
        _stage.HandlePolledInput(cursor);
        World.Step(dt);
        _stage.Redraw();
    }

    private void OnKeyPressed()
    {
        _postToUiThread(_reactToKeyPress);
    }

    // Counted here, because the world drops presses that come too close together.
    private void ReactToKeyPress()
    {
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
