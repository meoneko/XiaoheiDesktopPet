using System.IO;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Application-wide facade over the default <see cref="CharacterPackManager"/> and <see cref="CharacterSkinRegistry"/>.
/// </summary>
public static class SpritePackLoader
{
    private static readonly CharacterPackManager DefaultManagerInstance = CreateDefaultManager();
    private static readonly CharacterSkinRegistry DefaultRegistryInstance = new(DefaultManagerInstance);

    public static CharacterPackManager Manager => DefaultManagerInstance;
    public static CharacterSkinRegistry SkinRegistry => DefaultRegistryInstance;
    public static IReadOnlyList<PetSkin> Skins => DefaultRegistryInstance.Skins;

    public static CharacterSpritePack? GetPack(string skinId)
    {
        return DefaultManagerInstance.GetPack(skinId);
    }

    public static PetSkin GetSkinAt(int index)
    {
        IReadOnlyList<PetSkin> skins = DefaultRegistryInstance.Skins;
        if (skins.Count == 0)
        {
            return PetSkin.BuiltInSkins[0];
        }

        return skins[NormalizeSkinIndex(index)];
    }

    public static int NormalizeSkinIndex(int index)
    {
        int count = DefaultRegistryInstance.Skins.Count;
        if (count == 0)
        {
            return 0;
        }

        return ((index % count) + count) % count;
    }

    public static void RefreshSkins()
    {
        DefaultRegistryInstance.Refresh();
    }

    public static void StartWatching()
    {
        DefaultManagerInstance.StartWatching();
    }

    public static void StopWatching()
    {
        DefaultManagerInstance.StopWatching();
    }

    private static CharacterPackManager CreateDefaultManager()
    {
        string charactersRoot = ResolveDefaultCharactersRoot();
        return new CharacterPackManager(charactersRoot);
    }

    private static string ResolveDefaultCharactersRoot()
    {
        string baseDirChars = Path.Combine(AppContext.BaseDirectory, "Assets", "Characters");
        if (Directory.Exists(baseDirChars))
        {
            return baseDirChars;
        }

        string currentDirChars = Path.Combine(Environment.CurrentDirectory, "Assets", "Characters");
        if (Directory.Exists(currentDirChars))
        {
            return currentDirChars;
        }

        return baseDirChars;
    }
}
