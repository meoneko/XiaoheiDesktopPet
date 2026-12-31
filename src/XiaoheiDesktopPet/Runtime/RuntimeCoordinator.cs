using System.IO;
using XiaoheiDesktopPet.Audio;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Input;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using XiaoheiDesktopPet.Tray;
using XiaoheiDesktopPet.World;

namespace XiaoheiDesktopPet.Runtime;

public sealed class RuntimeCoordinator
{
    private const double ProgressTickIntervalSeconds = 1;
    private const double ShieldTextLift = 22;
    private static readonly Color ShieldTextColor = Color.FromRgb(115, 92, 200);

    private readonly InputWatch _input;
    private readonly GameGuard _guard;
    private readonly IFrameClock _clock;
    private readonly ICharacterPackWatcher _packWatcher;
    private readonly Action<Action> _postToUiThread;
    private readonly Action _shutdownApplication;
    private readonly StageSwitch _stages;
    private readonly Func<RuntimeCoordinator, ITrayIcon> _createTrayIcon;
    private readonly Func<RuntimeCoordinator, ISettingsWindow> _createSettingsWindow;
    private readonly PetStudioLauncher _studioLauncher;
    private readonly CompanionStages _companionStages;

    private ITrayIcon? _trayIcon;
    private ISettingsWindow? _settingsWindow;
    private double _lastFrameSeconds;
    private double _lastProgressTickSeconds;
    private bool _areServicesStarted;
    private bool _isStopped;

    public PetWorld World { get; }
    public SettingsStore Settings { get; }
    public ProgressStore Progress { get; }
    public TypingProgress Typing { get; }
    public ActivityProgress Activities { get; }
    public ActivityArbiter Arbiter { get; }
    public StageMode StageMode => Settings.Current.StageMode;
    public InputLevel InputLevel => _input.Level;
    public bool IsStageVisible => Desktop is { IsVisible: true };
    public CompanionHub Companion { get; }

    public DeskShortcut DeskShortcut => _stages.Shortcut;

    private IDesktopStage? Desktop => _stages.Desktop;

    public event Action? SkinsChanged;

    public RuntimeCoordinator(
        IKeyboardInput keyboard,
        IForegroundAppSource foreground,
        IFocusSource focus,
        IFrameClock clock,
        ICharacterPackWatcher packWatcher,
        CharacterSkinRegistry skins,
        SettingsStore settings,
        ProgressStore progress,
        TimeProvider time,
        SoundSynthesizer sound,
        Action<Action> postToUiThread,
        Action shutdownApplication,
        Func<RuntimeCoordinator, IDesktopStage>? createStage,
        Func<RuntimeCoordinator, ITrayIcon> createTrayIcon,
        Func<RuntimeCoordinator, ISettingsWindow> createSettingsWindow,
        Func<IDeskStage>? createDeskStage = null,
        IMouseInput? mouse = null,
        Func<RuntimeCoordinator, ICompanionOverlay?>? createOverlay = null,
        PetStudioLauncher? studioLauncher = null,
        ActivityArbiter? arbiter = null)
    {
        Arbiter = arbiter ?? new ActivityArbiter(settings);
        _input = new InputWatch(keyboard, foreground, focus, settings, time, postToUiThread, mouse);
        _guard = new GameGuard(
            foreground, () => settings.Current.GameGuard, () => _stages!.Desk, () => _companionStages!.Overlay);
        Typing = new TypingProgress(progress, time);
        Activities = new ActivityProgress(progress, Typing);
        Activities.UnlocksChanged += OnUnlocksChanged;
        _stages = new StageSwitch(
            settings, time, () => createStage?.Invoke(this), () => createDeskStage?.Invoke(), () => World!.CurrentSkin,
            postToUiThread, RefreshGuard, (message, link) => _trayIcon?.ShowNotice(message, link),
            () => World!.Sound.PlayPoke(), bridge => new DeskInput(_input, _guard, bridge), Activities, Arbiter);
        _clock = clock;
        Companion = new CompanionHub(
            settings.DataRoot, postToUiThread, () => clock.ElapsedSeconds, () => _companionStages!.IsHidden())
        {
            IsMoodHidden = () => _companionStages!.IsMoodHidden()
        };
        _packWatcher = packWatcher;
        _postToUiThread = postToUiThread;
        _shutdownApplication = shutdownApplication;
        _createTrayIcon = createTrayIcon;
        _createSettingsWindow = createSettingsWindow;
        _studioLauncher = studioLauncher ?? new PetStudioLauncher();

        Settings = settings;
        Progress = progress;
        World = new PetWorld(skins, settings.Current.MiniCount)
        {
            CurrentSkinIndex = SkinIndexOf(skins, settings.Current.SkinId),
            Sound = sound
        };
        World.Sound.Apply(settings.Current);
        _companionStages = new CompanionStages(
            Companion, _stages, _guard, World, settings, Arbiter, () => createOverlay?.Invoke(this));
        Companion.Sessions.Entered += new CompanionChimes(sound, () => settings.Current.CompanionFinishedChime).Hear;
        _input.ShieldChanged += OnShieldChanged;
        _input.ForegroundChanged += RefreshGuard;
        _input.KeyTyped += OnKeyTyped;
        _input.MouseSeen += OnMouseSeen;
        _input.Refresh();
        // Subscribed before any stage or menu, so they redraw from an already updated world.
        settings.Changed += OnSettingsChanged;
    }

    public void Start()
    {
        StopOnFailure(() =>
        {
            bool isSafeMode = Settings.Current.AntiCheatSafeMode;
            // In the mode there is no pet to show, so its window is not created until the mode is turned off.
            IDesktopStage? stage = isSafeMode ? null : _stages.CreateDesktop();
            _settingsWindow = _createSettingsWindow(this);
            _trayIcon = _createTrayIcon(this);
            _trayIcon.ShowShield(_input.ShieldReason);
            _trayIcon.ShowSafeMode(isSafeMode);
            ShowLoadNotices(_trayIcon);
            if (stage == null)
            {
                StartServices();
            }
            else
            {
                // The keyboard hook must wait for the first layout, or Windows can drop it while the UI thread is busy.
                stage.Open(() => StopOnFailure(StartServices));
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
        Companion.Dispose();
        _companionStages.Close();
        Settings.Dispose();
        Typing.Save();
        Progress.Dispose();
        _clock.Dispose();
        _packWatcher.AvailablePacksChanged -= OnAvailablePacksChanged;
        _packWatcher.ActivePackReloaded -= OnActivePackReloaded;
        _packWatcher.StopWatching();
        _guard.Stop();
        _input.Dispose();
        World.Sound.Dispose();
        _settingsWindow?.Close();
        _trayIcon?.Dispose();
        _stages.Close();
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
            _studioLauncher.CloseStarted();
            _shutdownApplication();
        });
    }

    public void ToggleStageVisibility()
    {
        _postToUiThread(() =>
        {
            if (_isStopped)
            {
                return;
            }

            if (Desktop is { IsVisible: true })
            {
                Desktop.Hide();
            }
            else
            {
                TryShowStage();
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
            if (_isStopped || !TryShowStage())
            {
                return;
            }

            World.SpawnFloatingText(
                World.MainCat.X, World.MainCat.HeadTopY - 22, "Mình đang ở đây!", Color.FromRgb(56, 132, 198));
        });
    }

    // For Windows lock and unlock: key releases on the lock screen never arrive.
    public void ResetInput()
    {
        _postToUiThread(_input.Reset);
    }

    public void LaunchPetStudio()
    {
        string activePackDir = Path.Combine(
            World.SkinRegistry.Packs.CharactersRootDirectory,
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
            World.SelectSkin(SkinIndexOf(World.SkinRegistry, current.SkinId));
        }

        if (current.MiniCount != previous.MiniCount)
        {
            World.SetMiniBlobCount(current.MiniCount);
        }

        World.Sound.Apply(current);
        if (current.StageMode != previous.StageMode)
        {
            ApplyStageMode();
        }

        if ((current.CompanionServer != previous.CompanionServer) || (current.CompanionPort != previous.CompanionPort))
        {
            ApplyCompanion();
        }

        if (current.GameGuard != previous.GameGuard)
        {
            RefreshGuard();
        }

        if (current.AntiCheatSafeMode != previous.AntiCheatSafeMode)
        {
            ApplySafeMode(current.AntiCheatSafeMode);
        }

        _input.Apply(previous, current);
    }

    // It reads no input, so Anti-Cheat Safe Mode leaves it running.
    private void ApplyCompanion()
        => Companion.Apply(Settings.Current.CompanionServer, Settings.Current.CompanionPort);

    private void ApplySafeMode(bool isOn)
    {
        // Written at once: after a choice that was lost, the next launch would not be in the state the user left.
        bool isSaved = Settings.TrySaveNow();
        _trayIcon?.ShowSafeMode(isOn);
        if (!isOn)
        {
            LeaveSafeMode();
            return;
        }

        EnterSafeMode();
        if (!isSaved)
        {
            _trayIcon?.ShowNotice(SettingLabels.SafeModeNotSaved);
        }
    }

    // Only our own observation stops: nothing here hides the pet from another program.
    private void EnterSafeMode()
    {
        _guard.Stop();
        _input.Stop();
        World.CancelPointerInteraction();
        _stages.Withdraw();
    }

    private void LeaveSafeMode() => _stages.Restore(() => StopOnFailure(StartObserving));

    private void ApplyStageMode()
    {
        if (Settings.Current.AntiCheatSafeMode)
        {
            _stages.ShowDesktopOnReturn();
            return;
        }

        World.CancelPointerInteraction();
        _stages.ApplyMode(() => StopOnFailure(StartObserving));
        RefreshGuard();
    }

    private void OnShieldChanged()
    {
        string? reason = _input.ShieldReason;
        World.IsEyeCovered = reason != null;
        _trayIcon?.ShowShield(reason);
        if ((reason != null) && _input.IsRunning)
        {
            World.SpawnFloatingText(World.MainCat.X, World.MainCat.HeadTopY - ShieldTextLift, reason, ShieldTextColor);
        }
    }

    // Counted here, because the world drops presses that come too close together.
    private void OnKeyTyped()
    {
        Typing.CountKey();
        World.OnGlobalKeyPressed(isDeskTyping: StageMode == StageMode.DualStage);
    }

    private void OnMouseSeen(MouseStroke stroke)
    {
        if ((stroke.Button != null) && stroke.IsDown)
        {
            Typing.CountCastInput();
        }
    }

    private void OnUnlocksChanged(IReadOnlyList<WardrobeItem> earned)
    {
        if (earned.Count > 0)
        {
            _trayIcon?.ShowNotice(SettingLabels.Earned(earned));
        }
    }

    // A skin that is gone shows the default; the saved id is kept, so it returns with its pack.
    private static int SkinIndexOf(CharacterSkinRegistry registry, string skinId)
    {
        IReadOnlyList<PetSkin> skins = registry.Skins;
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
            Settings.Current.AntiCheatSafeMode ? SettingLabels.SafeModeHidesPet : null,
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

        _areServicesStarted = true;
        StartObserving();
        ApplyCompanion();
        _packWatcher.AvailablePacksChanged += OnAvailablePacksChanged;
        _packWatcher.ActivePackReloaded += OnActivePackReloaded;
        _packWatcher.StartWatching();
        _lastFrameSeconds = _clock.ElapsedSeconds;
        _clock.Start(OnFrame);
        _stages.AllowDesk();
    }

    // Also the way back from Safe Mode, which can be turned on again before a new window is ready.
    private void StartObserving()
    {
        if (_isStopped || !_areServicesStarted || Settings.Current.AntiCheatSafeMode)
        {
            return;
        }

        _input.Start();
        _guard.Start(Desktop, _clock.ElapsedSeconds);
    }

    private void OnFrame()
    {
        _input.Tick();
        double now = _clock.ElapsedSeconds;
        if (now - _lastProgressTickSeconds >= ProgressTickIntervalSeconds)
        {
            _lastProgressTickSeconds = now;
            Typing.Tick();
            // A Store app may not be attached to its window yet when the foreground event arrives.
            _input.Refresh();
        }

        _guard.Tick(now);
        _stages.Tick();
        _companionStages.Tick(now);

        if (Settings.Current.AntiCheatSafeMode || (_stages.HasDesktop && (Desktop is { IsVisible: false })))
        {
            return;
        }

        double dt = now - _lastFrameSeconds;
        _lastFrameSeconds = now;
        if (dt <= 0)
        {
            return;
        }

        // With no 2D pet the world still advances, otherwise its key throttle would swallow every press.
        if (!_stages.HasDesktop || (Desktop == null))
        {
            World.Step(dt);
            return;
        }

        Point cursor = Desktop.CursorPosition;
        World.CursorPos = cursor;
        Desktop.HandlePolledInput(cursor);
        World.Step(dt);
        _companionStages.StepDesktop(now, dt);
        // Only drawing slows down: the world keeps every frame, so nothing in it changes pace.
        if (!_guard.IsStageCovered && _guard.IsFrameDue(now))
        {
            Desktop.Redraw();
        }
    }

    private bool TryShowStage()
    {
        if (Settings.Current.AntiCheatSafeMode)
        {
            _trayIcon?.ShowNotice(SettingLabels.SafeModeHidesPet);
            return false;
        }

        if (_stages.HasDesktop)
        {
            Desktop?.Show();
        }

        RefreshGuard();
        return _stages.HasDesktop;
    }

    private void RefreshGuard() => _guard.Refresh(_clock.ElapsedSeconds);

    private void OnAvailablePacksChanged(object? sender, EventArgs e)
    {
        _postToUiThread(() =>
        {
            World.SkinRegistry.Refresh();
            World.CurrentSkinIndex = SkinIndexOf(World.SkinRegistry, Settings.Current.SkinId);
            _stages.RefreshSkin();
            SkinsChanged?.Invoke();
        });
    }

    private void OnActivePackReloaded(object? sender, CharacterPackReloadedEventArgs e)
    {
        _postToUiThread(() => Desktop?.Redraw());
    }
}
