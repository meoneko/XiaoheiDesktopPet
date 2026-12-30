using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Settings;

namespace XiaoheiDesktopPet.SettingsUi;

public sealed class WardrobeViewModel
{
    private readonly SettingsStore _settings;
    private readonly Func<PetSkin> _skinOnScreen;
    private readonly List<SettingChoice> _choices = new();
    private (string Id, string Name) _cat;

    // The items offered depend on the cat, so another cat needs other choices.
    public event Action? CatChanged;

    public string CatName => _skinOnScreen().Name;

    private (string Id, string Name) CatOnScreen => (_skinOnScreen().Id, _skinOnScreen().Name);

    public WardrobeViewModel(SettingsStore settings, Func<PetSkin> skinOnScreen)
    {
        _settings = settings;
        _skinOnScreen = skinOnScreen;
        _cat = CatOnScreen;
    }

    // "Nothing" first, then what can be worn.
    public IReadOnlyList<SettingChoice> Choices(WardrobeSlot slot)
    {
        SettingChoice[] choices = WardrobeCatalog.For(_skinOnScreen().Id, slot)
            .Where(item => !item.IsLocked)
            .Select(item => Choice(slot, item.Id, item.Name))
            .Prepend(Choice(slot, null, SettingLabels.WearNothing))
            .ToArray();
        _choices.AddRange(choices);
        return choices;
    }

    public void Refresh()
    {
        if (CatOnScreen != _cat)
        {
            _cat = CatOnScreen;
            _choices.Clear();
            CatChanged?.Invoke();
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
        return WardrobeCatalog.Worn(skinId, _settings.Current.Outfits.For(skinId));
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
