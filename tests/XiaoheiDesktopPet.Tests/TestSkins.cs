using System.IO;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;

namespace XiaoheiDesktopPet.Tests;

// The built-in skins without any Character Pack, so no test depends on the art of this computer.
internal static class TestSkins
{
    public static CharacterSkinRegistry Create()
        => new(new CharacterPackManager(
            Path.Combine(Path.GetTempPath(), "xiaohei-no-characters"),
            debounceScheduler: new ManualDebounceScheduler()));

    public static PetWorld World(int miniCount = PetSettings.DefaultMiniCount) => new(Create(), miniCount);
}
