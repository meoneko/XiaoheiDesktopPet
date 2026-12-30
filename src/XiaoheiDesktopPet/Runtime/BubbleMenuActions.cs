using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;

namespace XiaoheiDesktopPet.Runtime;

/// <summary>
/// What the buttons of both Bubble Menu styles do. A trick closes the menu; a changed setting keeps it open,
/// and the menu draws itself again when the store reports the change.
/// </summary>
internal sealed class BubbleMenuActions
{
    private readonly PetWorld _world;
    private readonly SettingsStore _settings;
    private readonly Action _openSettings;

    public BubbleMenuActions(PetWorld world, SettingsStore settings, Action closeMenu, Action openSettings)
    {
        _world = world;
        _settings = settings;
        CloseMenu = closeMenu;
        _openSettings = openSettings;
    }

    public Action CloseMenu { get; }

    public void ToggleSlingshot()
    {
        _world.ToggleSlingshotMode();
        CloseMenu();
    }

    public void RecallAll()
    {
        _world.RecallAll();
        CloseMenu();
    }

    public void SetFormation(FormationMode formation)
    {
        _world.SetFormation(formation);
        CloseMenu();
    }

    public void ToggleMerge()
    {
        SetFormation(_world.CurrentFormation == FormationMode.MegaMerged ? FormationMode.FreeRoam : FormationMode.MegaMerged);
    }

    public void TakeNap()
    {
        _world.TriggerNapTime();
        CloseMenu();
    }

    public void ToggleMenuStyle()
    {
        _settings.Update(settings => settings with
        {
            MenuStyle = settings.MenuStyle == BubbleMenuStyle.NekoGlassCard
                ? BubbleMenuStyle.RadialCatWheel
                : BubbleMenuStyle.NekoGlassCard
        });
    }

    public void ToggleTaskbarPosition()
    {
        _settings.Update(settings => settings with { WalkInsideTaskbar = !settings.WalkInsideTaskbar });
    }

    public void ChangeMiniCount(int step)
    {
        _settings.Update(settings => settings with { MiniCount = settings.MiniCount + step });
    }

    public void SelectSkin(PetSkin skin)
    {
        _settings.Update(settings => settings with { SkinId = skin.Id });
    }

    public void OpenSettings()
    {
        CloseMenu();
        _openSettings();
    }
}
