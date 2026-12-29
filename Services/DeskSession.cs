using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

public sealed class DeskSession : IDisposable
{
    private readonly SettingsStore _settings;
    private readonly HostBridge _bridge;
    private readonly DeskHitTest _hitTest;
    private readonly DeskInput? _input;
    private bool _isTyping;

    public IDeskStage Desk { get; }

    public DeskSession(IDeskStage desk, SettingsStore settings, TimeProvider time, Func<PetSkin> skin, Action petted,
        Func<HostBridge, DeskInput>? createInput = null)
    {
        Desk = desk;
        _settings = settings;
        _bridge = new HostBridge(settings, skin, desk.Post);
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

    public void Tick()
    {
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

    // A new page knows nothing yet.
    private void OnPageReady()
    {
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
