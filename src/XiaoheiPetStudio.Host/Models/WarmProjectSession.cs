using System;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Host.Models;

/// <summary>
/// Holds a warm in-memory <see cref="StudioWorkspaceService"/> and metadata for an open Studio Project.
/// </summary>
public sealed class WarmProjectSession : IDisposable
{
    private bool _disposed;

    public WarmProjectSession(
        string handleId,
        string projectDirectory,
        StudioWorkspaceService workspace,
        string characterId,
        string displayName,
        string? badgeColorHex,
        DateTimeOffset lastAccessedUtc)
    {
        HandleId = handleId;
        ProjectDirectory = projectDirectory;
        Workspace = workspace;
        CharacterId = characterId;
        DisplayName = displayName;
        BadgeColorHex = badgeColorHex;
        LastAccessedUtc = lastAccessedUtc;
    }

    public string HandleId { get; }
    public string ProjectDirectory { get; }
    public StudioWorkspaceService Workspace { get; }
    public string CharacterId { get; set; }
    public string DisplayName { get; set; }
    public string? BadgeColorHex { get; set; }
    public DateTimeOffset LastAccessedUtc { get; set; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Workspace.Dispose();
    }
}
