using System;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Output of a walk cycle bake operation containing the horizontal sprite strip bitmap,
/// its matching anim.json WalkSheetConfig contract, and optional Grid Sheet synthesis diagnostics.
/// </summary>
public sealed class WalkBakeResult : IDisposable
{
    private bool _disposed;

    public WalkBakeResult(
        SKBitmap sheetBitmap,
        WalkSheetConfig config,
        GridBakeDiagnostics? gridDiagnostics = null)
    {
        SheetBitmap = sheetBitmap ?? throw new ArgumentNullException(nameof(sheetBitmap));
        Config = config ?? throw new ArgumentNullException(nameof(config));
        GridDiagnostics = gridDiagnostics;
    }

    public SKBitmap SheetBitmap { get; }
    public WalkSheetConfig Config { get; }
    public GridBakeDiagnostics? GridDiagnostics { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SheetBitmap.Dispose();
    }
}
