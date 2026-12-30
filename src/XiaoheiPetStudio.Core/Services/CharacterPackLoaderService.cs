using System;
using System.IO;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Loads an existing on-disk character pack (<c>rig.json</c>, <c>anim.json</c>, part PNGs, and optional
/// <c>walk_sheet.png</c>) into <see cref="StudioWorkspaceService"/> on Studio startup.
/// </summary>
public sealed class CharacterPackLoaderService
{
    public LoadedCharacterPackInfo LoadIntoWorkspace(string characterPackDirectory, StudioWorkspaceService workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);

        if (string.IsNullOrWhiteSpace(characterPackDirectory))
        {
            throw new ArgumentException("Character pack directory must be provided.", nameof(characterPackDirectory));
        }

        string fullPackDir = Path.GetFullPath(characterPackDirectory);
        string trimmedPackDir = fullPackDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string folderName = Path.GetFileName(trimmedPackDir);
        string outputRoot = Path.GetDirectoryName(trimmedPackDir) ?? fullPackDir;

        if (!Directory.Exists(fullPackDir))
        {
            return new LoadedCharacterPackInfo
            {
                CharacterId = folderName,
                DisplayName = folderName,
                OutputRootDirectory = outputRoot
            };
        }

        using StudioWorkspaceService loaded = workspace.CreateEmpty();
        string rigPath = Path.Combine(fullPackDir, "rig.json");
        if (File.Exists(rigPath))
        {
            try
            {
                loaded.RigConfig = CharacterPackJsonSerializer.DeserializeRig(File.ReadAllText(rigPath));
            }
            catch
            {
                loaded.RigConfig = new CharacterRigConfig();
            }
        }

        CharacterAnimationConfig? animConfig = null;
        string animPath = Path.Combine(fullPackDir, "anim.json");
        if (File.Exists(animPath))
        {
            try
            {
                animConfig = CharacterPackJsonSerializer.DeserializeAnimation(File.ReadAllText(animPath));
            }
            catch
            {
                animConfig = null;
            }
        }

        int loadedPartCount = 0;
        foreach (CharacterPartKind kind in Enum.GetValues<CharacterPartKind>())
        {
            string filePath = Path.Combine(fullPackDir, CharacterPartCatalog.GetFileName(kind));
            if (File.Exists(filePath))
            {
                try
                {
                    loaded.SetPartOverride(kind, filePath, requiresBackgroundRemoval: false);
                    loadedPartCount++;
                }
                catch
                {
                    // Skip unreadable sprite files gracefully.
                }
            }
        }

        bool loadedWalkSheet = TryLoadWalkSheet(fullPackDir, animConfig?.WalkSheet, loaded);
        workspace.ReplaceWith(loaded);

        string characterId = !string.IsNullOrWhiteSpace(animConfig?.CharacterId) ? animConfig.CharacterId : folderName;
        string displayName = !string.IsNullOrWhiteSpace(animConfig?.DisplayName) ? animConfig.DisplayName : folderName;
        string badgeColorHex = !string.IsNullOrWhiteSpace(animConfig?.BadgeColorHex)
            ? animConfig.BadgeColorHex
            : CharacterPackExportRequest.DefaultBadgeColorHex;

        return new LoadedCharacterPackInfo
        {
            CharacterId = characterId,
            DisplayName = displayName,
            BadgeColorHex = badgeColorHex,
            OutputRootDirectory = outputRoot,
            LoadedPartCount = loadedPartCount,
            LoadedWalkSheet = loadedWalkSheet
        };
    }

    private static bool TryLoadWalkSheet(
        string fullPackDir,
        WalkSheetConfig? walkSheetConfig,
        StudioWorkspaceService workspace)
    {
        if ((walkSheetConfig == null) || string.IsNullOrWhiteSpace(walkSheetConfig.File))
        {
            return false;
        }

        string walkSheetPath = Path.Combine(fullPackDir, walkSheetConfig.File);
        if (!File.Exists(walkSheetPath))
        {
            return false;
        }

        try
        {
            using FileStream stream = File.OpenRead(walkSheetPath);
            SKBitmap? bitmap = SKBitmap.Decode(stream);
            if ((bitmap == null) || (bitmap.Width <= 0) || (bitmap.Height <= 0))
            {
                bitmap?.Dispose();
                return false;
            }

            workspace.SetBakedWalkSheet(new WalkBakeResult(bitmap, walkSheetConfig));
            return true;
        }
        catch
        {
            return false;
        }
    }
}
