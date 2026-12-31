using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Settings;

namespace XiaoheiDesktopPet.Desk;

public sealed class DeskSession : IDisposable
{
    // From the end of the load; a page that has said nothing by then has failed to start.
    private static readonly TimeSpan ReadyTimeout = TimeSpan.FromSeconds(10);

    private readonly SettingsStore _settings;
    private readonly TimeProvider _time;
    private readonly HostBridge _bridge;
    private readonly DeskHitTest _hitTest;
    private readonly DeskInput? _input;
    private Action? _onReady;
    private Action<DeskStageFailure>? _onFailed;
    private long? _loadedAt;
    private bool _isPageReady;
    private bool _isTyping;

    public IDeskStage Desk { get; }
    public bool IsReady { get; private set; }

    public DeskSession(IDeskStage desk, SettingsStore settings, TimeProvider time, Func<PetSkin> skin, Action petted,
        ActivityProgress activities, Func<HostBridge, DeskInput>? createInput = null)
    {
        Desk = desk;
        _settings = settings;
        _time = time;
        _bridge = new HostBridge(settings, skin, desk.Post, activities);
        _hitTest = new DeskHitTest(desk, time, _bridge.AskWhatIsAt);
        _input = createInput?.Invoke(_bridge);
        _bridge.HitTested += _hitTest.Answer;
        _bridge.PageReady += OnPageReady;
        _bridge.CatPetted += petted;
        _bridge.MenuRequested += desk.OpenMenu;
        desk.MessageReceived += _bridge.Receive;
        desk.Moved += OnMoved;
        desk.LockShortcutPressed += ToggleLock;
        settings.Changed += OnSettingsChanged;
        Place(settings.Current);
    }

    public void Open(Action onReady, Action<DeskStageFailure> onFailed)
    {
        _onReady = onReady;
        _onFailed = onFailed;
        Desk.Open(OnPageLoaded, onFailed);
    }

    public void Tick()
    {
        if (!IsReady && (_loadedAt is long loadedAt) && (_time.GetElapsedTime(loadedAt) >= ReadyTimeout))
        {
            _loadedAt = null;
            _onFailed?.Invoke(DeskStageFailure.Crashed);
        }

        _hitTest.Tick(_settings.Current.DeskLocked);
        _input?.Tick();
    }

    public void SendSettings() => _bridge.SendSettings();

    // A mood is sent once, when it starts; the typing stays until it is told otherwise.
    public void Pose(bool isTyping, CompanionMood? mood)
    {
        if ((isTyping != _isTyping) || (mood != null))
        {
            _isTyping = isTyping;
            _bridge.SendPose(isTyping, mood);
        }
    }

    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _input?.Dispose();
        _bridge.Dispose();
        Desk.Close();
    }

    private void OnPageLoaded()
    {
        _loadedAt = _time.GetTimestamp();
        BecomeReady();
    }

    // The page can say it is ready before its load has ended.
    private void BecomeReady()
    {
        if (!IsReady && _isPageReady && (_loadedAt != null))
        {
            IsReady = true;
            _onReady?.Invoke();
        }
    }

    private void OnPageReady()
    {
        _isPageReady = true;
        BecomeReady();
        // A new page knows nothing yet.
        if (_isTyping)
        {
            _bridge.SendPose(_isTyping, mood: null);
        }
    }

    private void ToggleLock() => _settings.Update(settings => settings.WithDeskLockToggled());

    private void OnMoved(DeskPlace place) => _settings.Update(settings => settings with { DeskPlace = place });

    private void Place(PetSettings settings) => Desk.Place(settings.DeskPlace, settings.DeskZoom, settings.DeskLayout);

    // A new place needs nothing: only the window itself moves it.
    private void OnSettingsChanged(PetSettings previous, PetSettings current)
    {
        if ((current.DeskZoom != previous.DeskZoom) || (current.DeskLayout != previous.DeskLayout))
        {
            Place(current);
        }

        if (current.DeskLocked)
        {
            _hitTest.LetClicksThrough();
        }
    }
}
