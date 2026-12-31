using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Settings;

namespace XiaoheiDesktopPet.SettingsUi;

public sealed class WardrobeViewModel
{
    private readonly SettingsStore _settings;
    private readonly Func<PetSkin> _skinOnScreen;
    private readonly ActivityProgress? _activities;
    private readonly List<SettingChoice> _choices = new();
    private (string Id, string Name) _cat;

    // Another cat, or an item earned or locked again.
    public event Action? OfferChanged;

    public string CatName => _skinOnScreen().Name;

    private (string Id, string Name) CatOnScreen => (_skinOnScreen().Id, _skinOnScreen().Name);

    public WardrobeViewModel(SettingsStore settings, Func<PetSkin> skinOnScreen, ActivityProgress? activities = null)
    {
        _activities = activities;
        _settings = settings;
        _skinOnScreen = skinOnScreen;
        _cat = CatOnScreen;
    }

    // "Nothing" first, then what can be worn.
    public IReadOnlyList<SettingChoice> Choices(WardrobeSlot slot)
    {
        SettingChoice[] choices = WardrobeCatalog.For(_skinOnScreen().Id, slot)
            .Where(item => !WardrobeCatalog.IsLocked(item, _activities))
            .Select(item => Choice(slot, item.Id, item.Name))
            .Prepend(Choice(slot, null, SettingLabels.WearNothing))
            .ToArray();
        _choices.AddRange(choices);
        return choices;
    }

    public IEnumerable<WardrobeItem> LockedItems(WardrobeSlot slot)
        => WardrobeCatalog.Items.Where(item => (item.Slot == slot) && WardrobeCatalog.IsLocked(item, _activities));

    public void RefreshOffer()
    {
        _choices.Clear();
        OfferChanged?.Invoke();
    }

    public void Refresh()
    {
        if (CatOnScreen != _cat)
        {
            _cat = CatOnScreen;
            RefreshOffer();
            return;
        }

        foreach (SettingChoice choice in _choices.ToArray())
        {
            choice.Refresh();
        }
    }

    private SettingChoice Choice(WardrobeSlot slot, string? item, string name)
    {
        return new SettingChoice(name, () => Worn()[slot] == item, () => Wear(slot, item));
    }

    private Outfit Worn()
    {
        string skinId = _skinOnScreen().Id;
        return WardrobeCatalog.Worn(skinId, _settings.Current.Outfits.For(skinId), _activities);
    }

    private void Wear(WardrobeSlot slot, string? item)
    {
        string skinId = _skinOnScreen().Id;
        _settings.Update(settings => settings with
        {
            Outfits = settings.Outfits.With(skinId, settings.Outfits.For(skinId).Wearing(slot, item))
        });
    }
}
