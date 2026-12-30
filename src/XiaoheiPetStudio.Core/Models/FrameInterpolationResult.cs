using System;
using System.Collections.Generic;
using SkiaSharp;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Output of an <see cref="Services.IFrameInterpolator"/> execution containing synthesized frames
/// (owned by this instance) and per-pair synthesis diagnostics.
/// </summary>
public sealed class FrameInterpolationResult : IDisposable
{
    private bool _disposed;

    public FrameInterpolationResult(
        string interpolatorName,
        IReadOnlyList<SKBitmap> frames,
        IReadOnlyList<PairSynthesisDiagnostic> perPairDiagnostics,
        bool usedFallbackToSource = false,
        string? fallbackReason = null)
    {
        InterpolatorName = interpolatorName ?? throw new ArgumentNullException(nameof(interpolatorName));
        Frames = frames ?? throw new ArgumentNullException(nameof(frames));
        PerPairDiagnostics = perPairDiagnostics ?? throw new ArgumentNullException(nameof(perPairDiagnostics));
        UsedFallbackToSource = usedFallbackToSource;
        FallbackReason = fallbackReason;
    }

    public string InterpolatorName { get; }
    public IReadOnlyList<SKBitmap> Frames { get; }
    public IReadOnlyList<PairSynthesisDiagnostic> PerPairDiagnostics { get; }
    public bool UsedFallbackToSource { get; }
    public string? FallbackReason { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (SKBitmap frame in Frames)
        {
            frame.Dispose();
        }
    }
}
