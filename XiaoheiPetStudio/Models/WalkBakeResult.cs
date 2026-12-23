using System;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Output of a walk cycle bake operation containing the horizontal sprite strip bitmap
/// and its matching anim.json WalkSheetConfig contract.
/// </summary>
public sealed class WalkBakeResult : IDisposable
{
    private bool _disposed;

    public WalkBakeResult(SKBitmap sheetBitmap, WalkSheetConfig config)
    {
        SheetBitmap = sheetBitmap ?? throw new ArgumentNullException(nameof(sheetBitmap));
        Config = config ?? throw new ArgumentNullException(nameof(config));
    }

    public SKBitmap SheetBitmap { get; }
    public WalkSheetConfig Config { get; }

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
