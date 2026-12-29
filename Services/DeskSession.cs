using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

// One Desk Stage window from its opening to its closing: its page, its clicks, its place and its lock.
public sealed class DeskSession : IDisposable
{
    private readonly SettingsStore _settings;
    private readonly HostBridge _bridge;
    private readonly DeskHitTest _hitTest;

    public IDeskStage Desk { get; }

    public DeskSession(IDeskStage desk, SettingsStore settings, TimeProvider time, Func<PetSkin> skin, Action petted)
    {
        Desk = desk;
        _settings = settings;
        _bridge = new HostBridge(settings, skin, desk.Post);
        _hitTest = new DeskHitTest(desk, time, _bridge.AskWhatIsAt);
        _bridge.HitTested += _hitTest.Answer;
        _bridge.CatPetted += petted;
        _bridge.MenuRequested += desk.OpenMenu;
        desk.MessageReceived += _bridge.Receive;
        desk.Moved += OnMoved;
        desk.LockShortcutPressed += ToggleLock;
        settings.Changed += OnSettingsChanged;
        desk.Place(settings.Current.DeskPlace, settings.Current.DeskZoom);
    }

    public void Tick() => _hitTest.Tick(_settings.Current.DeskLocked);

    public void SendSettings() => _bridge.SendSettings();

    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _bridge.Dispose();
        Desk.Close();
    }

    private void ToggleLock() => _settings.Update(settings => settings with { DeskLocked = !settings.DeskLocked });

    private void OnMoved(DeskPlace place) => _settings.Update(settings => settings with { DeskPlace = place });

    // A new place needs nothing: only the window itself moves it.
    private void OnSettingsChanged(PetSettings previous, PetSettings current)
    {
        if (current.DeskZoom != previous.DeskZoom)
        {
            Desk.Place(current.DeskPlace, current.DeskZoom);
        }

        if (current.DeskLocked)
        {
            _hitTest.LetClicksThrough();
        }
    }
}
