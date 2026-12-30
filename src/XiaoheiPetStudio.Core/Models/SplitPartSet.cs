using System;
using System.Collections.Generic;
using SkiaSharp;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Disposable set of aligned, transparent articulated character layers sliced from one source bitmap.
/// </summary>
public sealed class SplitPartSet : IDisposable
{
    private bool _disposed;

    public SplitPartSet(
        SKBitmap mainHead,
        SKBitmap mainHeadCore,
        SKBitmap mainEarLeft,
        SKBitmap mainEarRight,
        SKBitmap mainBody,
        SKBitmap mainTail)
    {
        MainHead = mainHead ?? throw new ArgumentNullException(nameof(mainHead));
        MainHeadCore = mainHeadCore ?? throw new ArgumentNullException(nameof(mainHeadCore));
        MainEarLeft = mainEarLeft ?? throw new ArgumentNullException(nameof(mainEarLeft));
        MainEarRight = mainEarRight ?? throw new ArgumentNullException(nameof(mainEarRight));
        MainBody = mainBody ?? throw new ArgumentNullException(nameof(mainBody));
        MainTail = mainTail ?? throw new ArgumentNullException(nameof(mainTail));
    }

    public SKBitmap MainHead { get; }
    public SKBitmap MainHeadCore { get; }
    public SKBitmap MainEarLeft { get; }
    public SKBitmap MainEarRight { get; }
    public SKBitmap MainBody { get; }
    public SKBitmap MainTail { get; }

    public IEnumerable<KeyValuePair<CharacterPartKind, SKBitmap>> EnumerateParts()
    {
        yield return new KeyValuePair<CharacterPartKind, SKBitmap>(CharacterPartKind.MainHead, MainHead);
        yield return new KeyValuePair<CharacterPartKind, SKBitmap>(CharacterPartKind.MainHeadCore, MainHeadCore);
        yield return new KeyValuePair<CharacterPartKind, SKBitmap>(CharacterPartKind.MainEarLeft, MainEarLeft);
        yield return new KeyValuePair<CharacterPartKind, SKBitmap>(CharacterPartKind.MainEarRight, MainEarRight);
        yield return new KeyValuePair<CharacterPartKind, SKBitmap>(CharacterPartKind.MainBody, MainBody);
        yield return new KeyValuePair<CharacterPartKind, SKBitmap>(CharacterPartKind.MainTail, MainTail);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        MainHead.Dispose();
        MainHeadCore.Dispose();
        MainEarLeft.Dispose();
        MainEarRight.Dispose();
        MainBody.Dispose();
        MainTail.Dispose();
    }
}
