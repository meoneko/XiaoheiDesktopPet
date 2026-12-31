using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.Theme;
using XiaoheiDesktopPet.Tray;
using WinForms = System.Windows.Forms;

namespace XiaoheiDesktopPet.Desk;

public sealed class DeskMenu
{
    private readonly SettingsStore _settings;
    private readonly Func<IReadOnlyList<PetSkin>> _skins;
    private readonly Action<Action> _postToUiThread;
    private readonly Action _openWardrobe;
    private readonly ActivityArbiter _arbiter;
    private WinForms.ContextMenuStrip? _menu;

    public DeskMenu(
        SettingsStore settings,
        Func<IReadOnlyList<PetSkin>> skins,
        Action<Action> postToUiThread,
        Action openWardrobe,
        ActivityArbiter arbiter)
    {
        _arbiter = arbiter;
        _settings = settings;
        _skins = skins;
        _postToUiThread = postToUiThread;
        _openWardrobe = openWardrobe;
    }

    public WinForms.ContextMenuStrip Build()
    {
        Release();
        PetSettings current = _settings.Current;
        _menu = new WinForms.ContextMenuStrip { ShowCheckMargin = true };

        WinForms.ToolStripMenuItem lockItem = Item(
            SettingLabels.LockDesk, current.DeskLocked, s => s.WithDeskLockToggled());
        lockItem.ShortcutKeyDisplayString = DeskShortcut.Keys;
        lockItem.Tag = VectorIcons.IconPin;
        _menu.Items.Add(lockItem);

        var skinItem = new WinForms.ToolStripMenuItem(SettingLabels.Skin) { Tag = VectorIcons.IconPalette };
        foreach (PetSkin skin in _skins())
        {
            skinItem.DropDownItems.Add(Item(
                skin.Name,
                string.Equals(skin.Id, current.SkinId, StringComparison.OrdinalIgnoreCase),
                s => s with { SkinId = skin.Id }));
        }

        _menu.Items.Add(skinItem);
        _menu.Items.Add(new WinForms.ToolStripMenuItem(
            SettingLabels.OpenWardrobe, null, (_, _) => _postToUiThread(_openWardrobe))
        {
            Tag = VectorIcons.IconPalette
        });
        var activityItem = new WinForms.ToolStripMenuItem(SettingLabels.ActivityMenu) { Tag = VectorIcons.IconSpark };
        FillActivities(activityItem, _arbiter, _postToUiThread);
        _menu.Items.Add(activityItem);
        _menu.Items.Add(new WinForms.ToolStripSeparator());

        WinForms.ToolStripMenuItem closeItem = Item(
            SettingLabels.CloseDesk, false, s => s with { StageMode = StageMode.DesktopOnly });
        closeItem.Tag = VectorIcons.IconClose;
        _menu.Items.Add(closeItem);

        TrayMenuIcons.Apply(_menu);
        return _menu;
    }

    // Shared with the tray menu. The close entry is there only while an activity is chosen.
    public static void FillActivities(
        WinForms.ToolStripMenuItem parent, ActivityArbiter arbiter, Action<Action> run)
    {
        parent.DropDownItems.Clear();
        foreach ((string id, string name) in ActivityArbiter.All)
        {
            parent.DropDownItems.Add(new WinForms.ToolStripMenuItem(name, null, (_, _) => run(() => arbiter.Choose(id)))
            {
                Checked = arbiter.Chosen == id
            });
        }

        if (arbiter.Chosen != null)
        {
            parent.DropDownItems.Add(
                new WinForms.ToolStripMenuItem(SettingLabels.CloseActivity, null, (_, _) => run(arbiter.Close)));
        }
    }

    private void Release()
    {
        if (_menu != null)
        {
            TrayMenuIcons.Release(_menu);
            _menu.Dispose();
        }
    }

    // Run afterwards: closing the stage from inside its own menu would pull the window from under it.
    private WinForms.ToolStripMenuItem Item(string text, bool isChosen, Func<PetSettings, PetSettings> change)
        => new(text.Replace("&", "&&"), null, (_, _) => _postToUiThread(() => _settings.Update(change))) { Checked = isChosen };
}
