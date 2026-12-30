using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

public sealed class StudioWorkSnapshot
{
    private readonly string _settings;
    private readonly List<SKBitmap?> _images;

    public StudioWorkSnapshot(
        StudioWorkspaceService workspace,
        ImageCleanupOptions cleanupOptions,
        WalkProjectSettings walkSettings,
        string characterId,
        string displayName)
    {
        ArgumentNullException.ThrowIfNull(workspace);

        _settings = JsonSerializer.Serialize(new
        {
            characterId,
            displayName,
            cleanupOptions,
            walkSettings,
            workspace.SplitBounds,
            workspace.EnableAutoSplit,
            workspace.RigConfig,
            workspace.FillEyeSocketsSclera,
            workspace.ScleraColorHex,
            Parts = workspace.GetPartOverrides()
        });

        // Every load or bake makes a new bitmap, so the same instance means the same picture.
        _images = Enum.GetValues<CharacterPartKind>().Select(workspace.GetPartOverrideBitmap).ToList();
        _images.Add(workspace.RawSourceBitmap);
        _images.Add(workspace.WalkSourceBitmap);
        _images.Add(workspace.BakedWalkSheet?.SheetBitmap);
    }

    public bool IsSameWorkAs(StudioWorkSnapshot other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return (_settings == other._settings) && _images.SequenceEqual(other._images);
    }
}
