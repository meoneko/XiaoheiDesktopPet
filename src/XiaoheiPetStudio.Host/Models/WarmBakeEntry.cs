using System;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Host.Models;

/// <summary>
/// Holds a warm in-memory <see cref="WalkBakeResult"/> indexed by bake handle ID.
/// </summary>
public sealed class WarmBakeEntry : IDisposable
{
    private bool _disposed;

    public WarmBakeEntry(
        string bakeId,
        string projectHandleId,
        WalkBakeResult bakeResult,
        DateTimeOffset createdUtc)
    {
        BakeId = bakeId;
        ProjectHandleId = projectHandleId;
        BakeResult = bakeResult;
        CreatedUtc = createdUtc;
    }

    public string BakeId { get; }
    public string ProjectHandleId { get; }
    public WalkBakeResult BakeResult { get; }
    public DateTimeOffset CreatedUtc { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        BakeResult.Dispose();
    }
}
