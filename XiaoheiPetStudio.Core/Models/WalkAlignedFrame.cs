using System;
using SkiaSharp;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// A single aligned walk frame bitmap together with the source-to-cell mapping
/// used to project normalized eye-socket coordinates accurately into the final cell.
/// </summary>
public sealed class WalkAlignedFrame : IDisposable
{
    private bool _disposed;

    public WalkAlignedFrame(
        SKBitmap cellBitmap,
        SKRect contentSourceBounds,
        SKRect contentDestBounds,
        SKPoint? anchorInCell = null,
        float uniformScale = 1f)
    {
        CellBitmap = cellBitmap ?? throw new ArgumentNullException(nameof(cellBitmap));
        ContentSourceBounds = contentSourceBounds;
        ContentDestBounds = contentDestBounds;
        AnchorInCell = anchorInCell ?? new SKPoint(contentDestBounds.MidX, contentDestBounds.MidY);
        UniformScale = uniformScale;
    }

    public SKBitmap CellBitmap { get; }
    public SKRect ContentSourceBounds { get; }
    public SKRect ContentDestBounds { get; }
    public SKPoint AnchorInCell { get; }
    public float UniformScale { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CellBitmap.Dispose();
    }
}
