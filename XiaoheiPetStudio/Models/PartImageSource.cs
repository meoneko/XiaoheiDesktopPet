using System;
using SkiaSharp;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Represents an individual pre-split part image override supplied by the creator.
/// </summary>
public sealed class PartImageSource
{
    public PartImageSource(SKBitmap bitmap, bool requiresBackgroundRemoval = false)
    {
        Bitmap = bitmap ?? throw new ArgumentNullException(nameof(bitmap));
        RequiresBackgroundRemoval = requiresBackgroundRemoval;
    }

    public SKBitmap Bitmap { get; }

    /// <summary>
    /// True when the override still has a solid background that needs flood-fill removal;
    /// false for externally edited transparent PNGs.
    /// </summary>
    public bool RequiresBackgroundRemoval { get; }
}
