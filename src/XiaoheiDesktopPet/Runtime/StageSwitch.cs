using System.Drawing;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Settings;

namespace XiaoheiDesktopPet.Runtime;

// Which stages are up: the Stage Mode, Anti-Cheat Safe Mode and a failing Desk Stage all decide it.
internal sealed class StageSwitch
{
    private static readonly TimeSpan RepeatedCrashWindow = TimeSpan.FromMinutes(1);

    private readonly SettingsStore _settings;
    private readonly TimeProvider _time;
    private readonly Func<IDesktopStage?> _createDesktop;
    private readonly Func<IDeskStage?> _createDesk;
    private readonly Func<PetSkin> _skin;
    private readonly Action<Action> _postToUiThread;
    private readonly Action _raiseStages;
    private readonly Action<string, string?> _notify;
    private bool _showsDesktopAfterwards;
    private bool _isDeskAllowed;
    private long? _lastCrash;
    private readonly Action _petted;
    private readonly Func<HostBridge, DeskInput> _createInput;
    private readonly ActivityProgress _activities;
    private readonly ActivityArbiter _arbiter;
    private DeskSession? _session;

    public IDesktopStage? Desktop { get; private set; }
    public IDeskStage? Desk => _session?.Desk;
    // Null until the page can show something.
    public Rectangle? DeskBounds => _session is { IsReady: true } session ? session.Desk.Bounds : null;
    public DeskShortcut Shortcut { get; } = new();
    public bool HasDesktop => _settings.Current.HasDesktopStage;

    private StageMode Mode => _settings.Current.StageMode;

    public StageSwitch(
        SettingsStore settings,
        TimeProvider time,
        Func<IDesktopStage?> createDesktop,
        Func<IDeskStage?> createDesk,
        Func<PetSkin> skin,
        Action<Action> postToUiThread,
        Action raiseStages,
        Action<string, string?> notify,
        Action petted,
        Func<HostBridge, DeskInput> createInput,
        ActivityProgress activities,
        ActivityArbiter arbiter)
    {
        _activities = activities;
        _arbiter = arbiter;
        _createInput = createInput;
        _petted = petted;
        _settings = settings;
        _time = time;
        _createDesktop = createDesktop;
        _createDesk = createDesk;
        _skin = skin;
        _postToUiThread = postToUiThread;
        _raiseStages = raiseStages;
        _notify = notify;
    }

    // Null when the Stage Mode has no 2D pet. The caller opens it.
    public IDesktopStage? CreateDesktop()
    {
        if (HasDesktop)
        {
            Desktop = _createDesktop();
            if (Desktop != null)
            {
                Desktop.OrderDisturbed += _raiseStages;
            }
        }

        return Desktop;
    }

    // From then on the Desk Stage follows the Stage Mode; at launch the 2D pet comes first.
    public void AllowDesk()
    {
        _isDeskAllowed = true;
        SyncDesk();
    }

    public void ApplyMode(Action onDesktopOpened)
    {
        if (!HasDesktop)
        {
            Desktop?.Hide();
        }
        else if (Desktop != null)
        {
            Desktop.Show();
        }
        else
        {
            CreateDesktop()?.Open(onDesktopOpened);
        }

        SyncDesk();
    }

    public void Withdraw()
    {
        _showsDesktopAfterwards = Desktop?.IsVisible ?? false;
        Desktop?.Hide();
        SyncDesk();
    }

    // A mode chosen while withdrawn is a wish to see its pets.
    public void ShowDesktopOnReturn() => _showsDesktopAfterwards = true;

    public void Restore(Action onDesktopReady)
    {
        void Ready()
        {
            onDesktopReady();
            SyncDesk();
        }

        if ((Desktop == null) && (CreateDesktop() is IDesktopStage desktop))
        {
            desktop.Open(Ready);
            return;
        }

        if (HasDesktop && _showsDesktopAfterwards)
        {
            Desktop?.Show();
        }

        Ready();
    }

    // The skin files can change under the same skin.
    public void RefreshSkin() => _session?.SendSettings();

    public void Tick() => _session?.Tick();

    public void PoseDesk(bool isTyping, CompanionMood? mood) => _session?.Pose(isTyping, mood);

    public void Close()
    {
        _isDeskAllowed = false;
        CloseDesk();
        if (Desktop != null)
        {
            Desktop.OrderDisturbed -= _raiseStages;
            Desktop.Close();
        }
    }

    private void SyncDesk()
    {
        if ((Mode == StageMode.DesktopOnly) || _settings.Current.AntiCheatSafeMode)
        {
            CloseDesk();
            return;
        }

        if (!_isDeskAllowed || (Desk != null) || (_createDesk() is not IDeskStage desk))
        {
            return;
        }

        _session = new DeskSession(desk, _settings, _time, _skin, _petted, _activities, _arbiter, _createInput);
        _session.Open(
            () =>
            {
                if (desk == Desk)
                {
                    Shortcut.Report(desk.IsLockShortcutTaken);
                    _raiseStages();
                }
            },
            // Posted, so the window is not closed from inside one of its own events.
            failure => _postToUiThread(() => OnDeskFailed(desk, failure)));
    }

    private void CloseDesk()
    {
        DeskSession? session = _session;
        _session = null;
        session?.Dispose();
        Shortcut.Report(false);
    }

    private void OnDeskFailed(IDeskStage desk, DeskStageFailure failure)
    {
        if (desk != Desk)
        {
            return;
        }

        CloseDesk();
        if ((failure == DeskStageFailure.Crashed) && !HasCrashedRecently())
        {
            SyncDesk();
            return;
        }

        _lastCrash = null;
        _settings.Update(settings => settings with { StageMode = StageMode.DesktopOnly });
        switch (failure)
        {
            case DeskStageFailure.RuntimeMissing:
                _notify(SettingLabels.DeskRuntimeMissing, SettingLabels.DeskRuntimeLink);
                break;
            case DeskStageFailure.PageMissing:
                _notify(SettingLabels.DeskPageMissing, null);
                break;
            default:
                _notify(SettingLabels.DeskKeepsCrashing, null);
                break;
        }
    }

    private bool HasCrashedRecently()
    {
        bool isRecent = (_lastCrash is long crash) && (_time.GetElapsedTime(crash) < RepeatedCrashWindow);
        _lastCrash = _time.GetTimestamp();
        return isRecent;
    }
}
