using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;

namespace XiaoheiDesktopPet.Tests;

// The Settings window needs a companion section; this one has a server that is never started.
internal static class IdleCompanion
{
    public static CompanionViewModel For(SettingsStore settings)
        => new(settings, new CompanionHub(settings.DataRoot, _ => { }, () => 0));
}
