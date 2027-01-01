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
    private readonly ActivityArbiter _arbiter;
    // What the page was last asked to open, and whether it said it has.
    private string? _asked;
    private bool _isActivityOpen;
    private WandView? _wandView;

    public IDeskStage Desk { get; }
    public bool IsReady { get; private set; }

    public DeskSession(IDeskStage desk, SettingsStore settings, TimeProvider time, Func<PetSkin> skin, Action petted,
        ActivityProgress activities, ActivityArbiter arbiter, Func<HostBridge, DeskInput>? createInput = null)
    {
        Desk = desk;
        _arbiter = arbiter;
        _settings = settings;
        _time = time;
        _bridge = new HostBridge(settings, skin, desk.Post, activities);
        _hitTest = new DeskHitTest(desk, time, _bridge.AskWhatIsAt);
        _input = createInput?.Invoke(_bridge);
        _bridge.HitTested += _hitTest.Answer;
        _bridge.PageReady += OnPageReady;
        _bridge.CatPetted += petted;
        _bridge.MenuRequested += desk.OpenMenu;
        _bridge.ActivityReported += OnActivityReported;
        _bridge.ResizeRequested += OnResizeRequested;
        _bridge.PlaceRequested += OnPlaceRequested;
        _bridge.KeyboardRequested += OnKeyboardRequested;
        arbiter.Changed += SyncActivity;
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
        TickWand();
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
        // Unsubscribed first: the window is going, so nothing more is told to it.
        _arbiter.Changed -= SyncActivity;
        _arbiter.Close();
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
        // A page that was asked before is a new one: what it had open is gone with it.
        if (_asked != null)
        {
            EndActivity();
        }

        SyncActivity();
        // A new page knows nothing yet.
        if (_isTyping)
        {
            _bridge.SendPose(_isTyping, mood: null);
        }
    }

    private void SyncActivity()
    {
        string? chosen = _arbiter.Chosen;
        if (!_isPageReady || (chosen == _asked))
        {
            return;
        }

        _asked = chosen;
        _isActivityOpen = false;
        TakeWindowBack();
        if (chosen == null)
        {
            _bridge.SendCloseActivity();
        }
        else
        {
            _bridge.SendOpenActivity(chosen);
        }
    }

    // Forgotten first, so that the arbiter closing sends the page nothing.
    private void EndActivity()
    {
        _asked = null;
        _isActivityOpen = false;
        TakeWindowBack();
        _arbiter.Close();
    }

    // The page reports what the host did not do: a chunk that loaded, failed, or closed itself.
    private void OnActivityReported(string activity, bool isOpen)
    {
        if (activity != _asked)
        {
            return;
        }

        if (isOpen)
        {
            _isActivityOpen = true;
            if (activity == ActivityArbiter.Wand)
            {
                _wandView = null;
                Desk.StartWand();
            }
        }
        else
        {
            EndActivity();
        }
    }

    // The page of the piano says whether its way of playing reads the keyboard. Over a fullscreen app or behind
    // the Privacy Shield nothing is taken, and a click works once that has ended.
    private void OnKeyboardRequested(bool isWanted)
    {
        if (_isActivityOpen && (_asked == ActivityArbiter.Piano))
        {
            Desk.HoldKeyboard(isWanted, takeNow: _input?.MayTakeKeyboard ?? true);
        }
    }

    private void OnResizeRequested(System.Drawing.Size size)
    {
        if (_isActivityOpen)
        {
            Desk.Resize(size);
        }
    }

    private void OnPlaceRequested(System.Drawing.PointF place)
    {
        if (_isActivityOpen && (_asked == ActivityArbiter.Wand))
        {
            Desk.MoveWand(place);
        }
    }

    private void TickWand()
    {
        if (!_isActivityOpen || (_asked != ActivityArbiter.Wand))
        {
            return;
        }

        WandView? view = Desk.UpdateWand(_input?.MayPlay ?? true);
        if ((view != null) && (view != _wandView))
        {
            _wandView = view;
            _bridge.SendWandView(view);
        }
    }

    // The next activity asks for its own size.
    private void TakeWindowBack()
    {
        Desk.EndWand();
        Desk.HoldKeyboard(false, takeNow: false);
        Desk.Resize(null);
    }

    private void ToggleLock() => _settings.Update(settings => settings.WithDeskLockToggled());

    private void OnMoved(DeskPlace place) => _settings.Update(settings => settings with { DeskPlace = place });

    private void Place(PetSettings settings) => Desk.Place(settings.DeskPlace, settings.DeskZoom, settings.DeskLayout);

    // A new place needs nothing: only the window itself moves it.
    private void OnSettingsChanged(PetSettings previous, PetSettings current)
    {
        if ((current.DeskZoom != previous.DeskZoom) || (current.DeskLayout != previous.DeskLayout))
        {
            // An activity does not live through a new size of the stage.
            _arbiter.Close();
            Place(current);
        }

        if (current.DeskLocked)
        {
            _hitTest.LetClicksThrough();
        }
    }
}
