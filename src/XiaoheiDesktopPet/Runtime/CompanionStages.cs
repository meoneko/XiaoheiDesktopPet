using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;
using Rectangle = System.Drawing.Rectangle;

namespace XiaoheiDesktopPet.Runtime;

// Companion Sessions show on one stage: the Desk Stage while its window is up, else the 2D pet.
internal sealed class CompanionStages
{
    private readonly CompanionHub _hub;
    private readonly StageSwitch _stages;
    private readonly GameGuard _guard;
    private readonly PetWorld _world;
    private readonly SettingsStore _settings;
    private readonly Func<ICompanionOverlay?> _createOverlay;
    private readonly ActivityArbiter _arbiter;
    private readonly TypingPose _typingPose = new();
    private double _sentMoodSeconds = double.NegativeInfinity;

    public ICompanionOverlay? Overlay { get; private set; }

    private Rectangle? DeskBounds => _stages.DeskBounds;

    public CompanionStages(
        CompanionHub hub,
        StageSwitch stages,
        GameGuard guard,
        PetWorld world,
        SettingsStore settings,
        ActivityArbiter arbiter,
        Func<ICompanionOverlay?> createOverlay)
    {
        _arbiter = arbiter;
        _hub = hub;
        _stages = stages;
        _guard = guard;
        _world = world;
        _settings = settings;
        _createOverlay = createOverlay;
    }

    // Every way the user cannot see the stage that shows them.
    public bool IsHidden()
    {
        if (_settings.Current.AntiCheatSafeMode)
        {
            return true;
        }

        if (DeskBounds != null)
        {
            return _guard.IsDeskCovered;
        }

        if ((_stages.Desktop is not { IsVisible: true } desktop) || _guard.IsStageCovered)
        {
            return true;
        }

        PetEntity cat = _world.MainCat;
        return _guard.IsOn && _guard.IsCoveredAt(desktop.ToScreen(new Point(cat.X, cat.CenterY)));
    }

    // The 3D cat shows nothing of a mood behind the Privacy Shield.
    public bool IsMoodHidden() => (DeskBounds != null) && _world.IsEyeCovered;

    public void Tick(double now)
    {
        _hub.Expire();
        // A hidden window keeps its picture, so it is drawn once more without the note.
        if (IsHidden() && _hub.Cues.Drop())
        {
            _stages.Desktop?.Redraw();
        }

        Rectangle? desk = DeskBounds;
        if (_stages.Desktop is IDesktopStage desktop)
        {
            desktop.ShowsCompanion = desk == null;
        }

        bool isShown = (desk != null) && !IsHidden();
        if (isShown && ((_hub.Stack.Badges.Count > 0) || (_hub.Cues.Note != null)))
        {
            Overlay ??= _createOverlay();
            Overlay?.Follow(desk!.Value);
        }
        else
        {
            Overlay?.Hide();
        }

        Pose(isShown, now);
    }

    public void StepDesktop(double now, double dt)
    {
        bool isHere = DeskBounds == null;
        _typingPose.Step(_world, isHere && _hub.Sessions.IsAnyCoding, dt);
        if (isHere)
        {
            _hub.Cues.Step(_world, now);
        }
    }

    public void Close() => Overlay?.Close();

    private void Pose(bool isShown, double now)
    {
        // The cat of an open activity acts out no session.
        bool isPosing = isShown && (_arbiter.Chosen == null);
        CompanionMood? mood = null;
        if (isShown && (_hub.Cues.MoodShownSeconds != _sentMoodSeconds))
        {
            // Marked as sent even when not acted out, so that closing the activity does not replay it.
            mood = isPosing ? _hub.Cues.ActiveMood(now) : null;
            _sentMoodSeconds = _hub.Cues.MoodShownSeconds;
        }

        _stages.PoseDesk(isPosing && _hub.Sessions.IsAnyCoding && !_world.IsEyeCovered, mood);
    }
}
