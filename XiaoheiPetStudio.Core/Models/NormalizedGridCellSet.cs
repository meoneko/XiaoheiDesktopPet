using System;
using System.Collections.Generic;
using SkiaSharp;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Result of 3-step Grid Sheet pre-normalization containing uniform-scale, anchor-aligned
/// RGBA bitmaps and the exact pixel coordinate of the fixed Anchor Point in the working canvas.
/// </summary>
public sealed class NormalizedGridCellSet : IDisposable
{
    private bool _disposed;

    public NormalizedGridCellSet(
        IReadOnlyList<SKBitmap> cells,
        SKPoint anchorInWorkingCanvas,
        IReadOnlyList<GridFrameLandmarks>? normalizedLandmarks = null)
    {
        Cells = cells ?? throw new ArgumentNullException(nameof(cells));
        AnchorInWorkingCanvas = anchorInWorkingCanvas;
        NormalizedLandmarks = normalizedLandmarks;
    }

    public IReadOnlyList<SKBitmap> Cells { get; }
    public SKPoint AnchorInWorkingCanvas { get; }
    public IReadOnlyList<GridFrameLandmarks>? NormalizedLandmarks { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (SKBitmap cell in Cells)
        {
            cell.Dispose();
        }
    }
}
