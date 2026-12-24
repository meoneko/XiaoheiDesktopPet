using System;
using SkiaSharp;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Intermediate warped RGBA buffers and Forward-Backward occlusion masks produced for a single
/// synthesized keyframe pair.
/// </summary>
internal sealed class WarpedPairBuffers : IDisposable
{
    private bool _disposed;

    public WarpedPairBuffers(
        SKBitmap frame,
        SKColor[] warpedA,
        SKColor[] warpedB,
        bool[] occludedA,
        bool[] occludedB)
    {
        Frame = frame;
        WarpedA = warpedA;
        WarpedB = warpedB;
        OccludedA = occludedA;
        OccludedB = occludedB;
    }

    public SKBitmap Frame { get; }
    public SKColor[] WarpedA { get; }
    public SKColor[] WarpedB { get; }
    public bool[] OccludedA { get; }
    public bool[] OccludedB { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Frame.Dispose();
    }
}
