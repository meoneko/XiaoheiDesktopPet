using System;
using System.Collections.Generic;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Owns a <see cref="LivePreviewAssetSet"/> and disposes any temporary bitmaps created during preview setup.
/// </summary>
public sealed class LivePreviewAssetBundle : IDisposable
{
    private readonly List<IDisposable> _ownedResources;
    private bool _disposed;

    public LivePreviewAssetBundle(LivePreviewAssetSet assets, List<IDisposable> ownedResources)
    {
        Assets = assets ?? throw new ArgumentNullException(nameof(assets));
        _ownedResources = ownedResources ?? throw new ArgumentNullException(nameof(ownedResources));
    }

    public LivePreviewAssetSet Assets { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (IDisposable resource in _ownedResources)
        {
            resource.Dispose();
        }

        _ownedResources.Clear();
    }
}
