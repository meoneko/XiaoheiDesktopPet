using System;
using System.Collections.Generic;
using System.IO;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Manages warm in-memory <see cref="WarmProjectSession"/> and <see cref="WarmBakeEntry"/>
/// instances indexed by handle ID and project path.
/// </summary>
internal sealed class WarmSessionRegistry : IDisposable
{
    private readonly object _sync = new();
    private readonly Dictionary<string, WarmProjectSession> _sessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, WarmBakeEntry> _warmBakes = new(StringComparer.OrdinalIgnoreCase);
    private readonly ImageCleanupService _cleanupService;
    private readonly AtomicPackExporter _exporter;
    private readonly StudioProjectService _projectService;
    private readonly Func<DateTimeOffset> _utcNowProvider;
    private int _nextHandleId;
    private int _nextBakeId;
    private bool _disposed;

    public WarmSessionRegistry(
        ImageCleanupService cleanupService,
        AtomicPackExporter exporter,
        StudioProjectService projectService,
        Func<DateTimeOffset> utcNowProvider)
    {
        _cleanupService = cleanupService ?? throw new ArgumentNullException(nameof(cleanupService));
        _exporter = exporter ?? throw new ArgumentNullException(nameof(exporter));
        _projectService = projectService ?? throw new ArgumentNullException(nameof(projectService));
        _utcNowProvider = utcNowProvider ?? throw new ArgumentNullException(nameof(utcNowProvider));
    }

    public int SessionCount
    {
        get
        {
            lock (_sync)
            {
                return _sessions.Count;
            }
        }
    }

    public int BakeCount
    {
        get
        {
            lock (_sync)
            {
                return _warmBakes.Count;
            }
        }
    }

    public WarmProjectSession CreateProject(
        string projectPath,
        string? characterId,
        string? displayName,
        string? badgeColorHex,
        string? rawImagePath)
    {
        lock (_sync)
        {
            string normalizedPath = Path.GetFullPath(projectPath);
            if (StudioProjectService.IsStudioProjectDirectory(normalizedPath))
            {
                throw new InvalidOperationException(
                    $"'{normalizedPath}' already holds a Studio Project. Open it, or create the new one in another folder.");
            }

            string resolvedCharacterId = string.IsNullOrWhiteSpace(characterId)
                ? Path.GetFileName(normalizedPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
                : characterId;
            string resolvedDisplayName = displayName ?? resolvedCharacterId;

            DisposeSessionIfPresent(normalizedPath);

            var workspace = new StudioWorkspaceService(_cleanupService, _exporter);
            try
            {
                if (!string.IsNullOrWhiteSpace(rawImagePath))
                {
                    workspace.LoadRawImage(rawImagePath);
                }

                StudioProjectManifest manifest = _projectService.SaveProject(
                    normalizedPath,
                    workspace,
                    resolvedCharacterId,
                    resolvedDisplayName,
                    badgeColorHex);

                return RegisterSession(
                    normalizedPath,
                    workspace,
                    manifest.CharacterId,
                    manifest.DisplayName,
                    manifest.BadgeColorHex);
            }
            catch
            {
                workspace.Dispose();
                throw;
            }
        }
    }

    public WarmProjectSession OpenProject(string projectPath, bool reload, out bool wasWarm)
    {
        lock (_sync)
        {
            string normalizedPath = Path.GetFullPath(projectPath);
            if (reload)
            {
                DisposeSessionIfPresent(normalizedPath);
            }

            return EnsureSession(normalizedPath, out wasWarm);
        }
    }

    public WarmProjectSession EnsureSession(string normalizedPath, out bool wasWarm)
    {
        lock (_sync)
        {
            if (_sessions.TryGetValue(normalizedPath, out WarmProjectSession? existing))
            {
                wasWarm = !Refresh(existing);
                return existing;
            }

            wasWarm = false;
            return OpenAndRegisterSession(normalizedPath);
        }
    }

    // The Studio may have saved the project since; writing the older copy back would undo that work.
    private bool Refresh(WarmProjectSession session)
    {
        session.LastAccessedUtc = _utcNowProvider();
        if (!StudioProjectService.IsNewerOnDisk(session.ProjectDirectory, session.Workspace))
        {
            return false;
        }

        if (session.Workspace.HasUnsavedWork)
        {
            throw new InvalidOperationException(
                $"'{session.ProjectDirectory}' was saved elsewhere while this session holds unsaved changes. "
                + "Open it with reload to take the saved version, then make the changes again.");
        }

        StudioProjectManifest manifest = _projectService.OpenProject(session.ProjectDirectory, session.Workspace).Manifest;
        session.CharacterId = manifest.CharacterId;
        session.DisplayName = manifest.DisplayName;
        session.BadgeColorHex = manifest.BadgeColorHex;
        return true;
    }

    private WarmProjectSession OpenAndRegisterSession(string normalizedPath)
    {
        var workspace = new StudioWorkspaceService(_cleanupService, _exporter);
        try
        {
            StudioProjectOpenResult openResult = _projectService.OpenProject(normalizedPath, workspace);
            return RegisterSession(
                normalizedPath,
                workspace,
                openResult.Manifest.CharacterId,
                openResult.Manifest.DisplayName,
                openResult.Manifest.BadgeColorHex);
        }
        catch
        {
            workspace.Dispose();
            throw;
        }
    }

    public WarmProjectSession ResolveSession(string handleOrProjectPath)
    {
        if (string.IsNullOrWhiteSpace(handleOrProjectPath))
        {
            throw new ArgumentException("Project handle or path cannot be empty.", nameof(handleOrProjectPath));
        }

        lock (_sync)
        {
            foreach (WarmProjectSession session in _sessions.Values)
            {
                if (string.Equals(session.HandleId, handleOrProjectPath, StringComparison.OrdinalIgnoreCase))
                {
                    Refresh(session);
                    return session;
                }
            }

            string normalizedPath = Path.GetFullPath(handleOrProjectPath);
            return EnsureSession(normalizedPath, out _);
        }
    }

    public IReadOnlyList<WarmProjectSession> GetSessions()
    {
        lock (_sync)
        {
            return new List<WarmProjectSession>(_sessions.Values);
        }
    }

    public bool CloseSession(string handleOrProjectPath)
    {
        lock (_sync)
        {
            foreach (WarmProjectSession session in _sessions.Values)
            {
                if (string.Equals(session.HandleId, handleOrProjectPath, StringComparison.OrdinalIgnoreCase))
                {
                    return DisposeSessionIfPresent(session.ProjectDirectory);
                }
            }

            string normalizedPath = Path.GetFullPath(handleOrProjectPath);
            return DisposeSessionIfPresent(normalizedPath);
        }
    }

    public string RegisterBake(string projectHandleId, WalkBakeResult bakeResult)
    {
        lock (_sync)
        {
            _nextBakeId++;
            string bakeId = $"bake-{_nextBakeId}";
            var entry = new WarmBakeEntry(bakeId, projectHandleId, bakeResult, _utcNowProvider());
            _warmBakes[bakeId] = entry;
            return bakeId;
        }
    }

    public WarmBakeEntry ResolveBake(string bakeId)
    {
        lock (_sync)
        {
            if (!_warmBakes.TryGetValue(bakeId, out WarmBakeEntry? entry))
            {
                throw new KeyNotFoundException($"Warm bake handle '{bakeId}' was not found.");
            }

            return entry;
        }
    }

    public IReadOnlyList<WarmBakeHandleSummary> ListBakes()
    {
        lock (_sync)
        {
            var list = new List<WarmBakeHandleSummary>(_warmBakes.Count);
            foreach (WarmBakeEntry entry in _warmBakes.Values)
            {
                list.Add(new WarmBakeHandleSummary
                {
                    BakeId = entry.BakeId,
                    ProjectHandleId = entry.ProjectHandleId,
                    Config = entry.BakeResult.Config,
                    CreatedUtc = entry.CreatedUtc
                });
            }

            return list;
        }
    }

    private WarmProjectSession RegisterSession(
        string normalizedPath,
        StudioWorkspaceService workspace,
        string characterId,
        string displayName,
        string? badgeColorHex)
    {
        _nextHandleId++;
        string handleId = $"ws-{_nextHandleId}";
        var session = new WarmProjectSession(
            handleId,
            normalizedPath,
            workspace,
            characterId,
            displayName,
            badgeColorHex,
            _utcNowProvider());
        _sessions[normalizedPath] = session;
        return session;
    }

    private bool DisposeSessionIfPresent(string normalizedPath)
    {
        if (!_sessions.TryGetValue(normalizedPath, out WarmProjectSession? existing))
        {
            return false;
        }

        _sessions.Remove(normalizedPath);
        RemoveBakesForProject(existing.HandleId);
        existing.Dispose();
        return true;
    }

    private void RemoveBakesForProject(string projectHandleId)
    {
        var toRemove = new List<string>();
        foreach (KeyValuePair<string, WarmBakeEntry> kvp in _warmBakes)
        {
            if (string.Equals(kvp.Value.ProjectHandleId, projectHandleId, StringComparison.OrdinalIgnoreCase))
            {
                toRemove.Add(kvp.Key);
            }
        }

        foreach (string bakeId in toRemove)
        {
            if (_warmBakes.Remove(bakeId, out WarmBakeEntry? entry))
            {
                entry.Dispose();
            }
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            foreach (WarmBakeEntry bake in _warmBakes.Values)
            {
                bake.Dispose();
            }

            _warmBakes.Clear();

            foreach (WarmProjectSession session in _sessions.Values)
            {
                session.Dispose();
            }

            _sessions.Clear();
        }
    }
}
