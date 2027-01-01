using XiaoheiDesktopPet.Settings;

namespace XiaoheiDesktopPet.Desk;

// Which Desk Activity the user wants open: at most one, and none without a Desk Stage to show it.
public sealed class ActivityArbiter
{
    // The names the page of the stage knows them by.
    public const string Fishing = "fishing";
    public const string Cafe = "cafe";
    public const string Wand = "wand";
    public const string Piano = "piano";

    public static readonly IReadOnlyList<(string Id, string Name)> All = new[]
    {
        (Fishing, SettingLabels.Fishing), (Cafe, SettingLabels.Cafe), (Wand, SettingLabels.Wand), (Piano, SettingLabels.Piano)
    };

    private readonly SettingsStore _settings;

    public string? Chosen { get; private set; }

    public event Action? Changed;

    public ActivityArbiter(SettingsStore settings)
    {
        _settings = settings;
    }

    // With the stage off this also turns it on; the choice waits for its page.
    public void Choose(string activity)
    {
        if (_settings.Current.AntiCheatSafeMode)
        {
            return;
        }

        Set(activity);
        if (!_settings.Current.HasDeskStage)
        {
            _settings.Update(settings => settings with { StageMode = StageMode.DualStage });
        }
    }

    public void Close() => Set(null);

    private void Set(string? activity)
    {
        if (activity != Chosen)
        {
            Chosen = activity;
            Changed?.Invoke();
        }
    }
}
