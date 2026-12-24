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
        string charactersRoot = ResolveDefaultCharactersRoot(AppContext.BaseDirectory, Environment.CurrentDirectory);
        return new CharacterPackManager(charactersRoot);
    }

    private const int MaxWorkspaceSearchDepth = 6;
    private const string DesktopPetProjectFileName = "XiaoheiDesktopPet.csproj";
    private const string SolutionFileName = "XiaoheiDesktopPet.sln";

    public static string ResolveDefaultCharactersRoot(string baseDirectory, string currentDirectory)
    {
        // When running from a dev build output (e.g. bin/Debug/net10.0-windows), prefer the live workspace
        // Assets/Characters folder so Studio and AI Connector exports trigger hot-reload immediately.
        string? workspaceChars = TryFindWorkspaceCharactersRoot(baseDirectory)
            ?? TryFindWorkspaceCharactersRoot(currentDirectory);
        if (workspaceChars is not null)
        {
            return workspaceChars;
        }

        string baseDirChars = Path.Combine(baseDirectory, "Assets", "Characters");
        if (Directory.Exists(baseDirChars))
        {
            return baseDirChars;
        }

        string currentDirChars = Path.Combine(currentDirectory, "Assets", "Characters");
        if (Directory.Exists(currentDirChars))
        {
            return currentDirChars;
        }

        return baseDirChars;
    }

    private static string? TryFindWorkspaceCharactersRoot(string startDirectory)
    {
        if (string.IsNullOrWhiteSpace(startDirectory))
        {
            return null;
        }

        DirectoryInfo? current = new DirectoryInfo(startDirectory);
        for (int depth = 0; (depth < MaxWorkspaceSearchDepth) && (current != null); depth++)
        {
            bool isRepoRoot = File.Exists(Path.Combine(current.FullName, DesktopPetProjectFileName))
                || File.Exists(Path.Combine(current.FullName, SolutionFileName));
            if (isRepoRoot)
            {
                string candidate = Path.Combine(current.FullName, "Assets", "Characters");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
            }

            current = current.Parent;
        }

        return null;
    }
}
