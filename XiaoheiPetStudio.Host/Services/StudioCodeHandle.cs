using System;
using System.Collections.Generic;
using System.Threading;
using SkiaSharp;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Warm workspace handle (<c>Studio</c>) exposed to Roslyn Code Mode scripts for opening,
/// inspecting, importing, baking, saving, and exporting Studio Projects without reloading bitmaps.
/// </summary>
public sealed class StudioCodeHandle
{
    private readonly StudioHostDispatcher _dispatcher;
    private readonly CancellationToken _cancellationToken;

    public StudioCodeHandle(StudioHostDispatcher dispatcher, CancellationToken cancellationToken)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _cancellationToken = cancellationToken;
    }

    public string Create(
        string projectPath,
        string? characterId = null,
        string? displayName = null,
        string? badgeColorHex = null,
        string? rawImagePath = null)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.CreateWarmProject(
            projectPath,
            characterId,
            displayName,
            badgeColorHex,
            rawImagePath);
        return session.HandleId;
    }

    public string Open(string projectPath, bool reload = false)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.OpenWarmProject(projectPath, reload);
        return session.HandleId;
    }

    public StudioWorkspaceService GetWorkspace(string handleOrProjectPath)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        return _dispatcher.ResolveWarmSession(handleOrProjectPath).Workspace;
    }

    public WarmHandleSummary GetSummary(string handleOrProjectPath)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.ResolveWarmSession(handleOrProjectPath);
        return ToSummary(session);
    }

    public IReadOnlyList<WarmHandleSummary> ListHandles()
    {
        _cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<WarmProjectSession> sessions = _dispatcher.GetWarmSessions();
        var list = new List<WarmHandleSummary>(sessions.Count);
        foreach (WarmProjectSession session in sessions)
        {
            list.Add(ToSummary(session));
        }

        return list;
    }

    public void ImportRaw(string handleOrProjectPath, string imagePath)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.ResolveWarmSession(handleOrProjectPath);
        session.Workspace.LoadRawImage(imagePath);
    }

    public void ImportWalk(string handleOrProjectPath, string imagePath)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.ResolveWarmSession(handleOrProjectPath);
        session.Workspace.LoadWalkSourceImage(imagePath);
    }

    public void ImportPart(
        string handleOrProjectPath,
        CharacterPartKind partKind,
        string imagePath,
        bool requiresBackgroundRemoval = true)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.ResolveWarmSession(handleOrProjectPath);
        session.Workspace.SetPartOverride(partKind, imagePath, requiresBackgroundRemoval);
    }

    public string BakeWalk(
        string handleOrProjectPath,
        GaitProfile? profile = null,
        int? frameCount = null,
        int? fps = null,
        int? frameWidth = null,
        int? frameHeight = null,
        bool persistToWorkspace = true)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.ResolveWarmSession(handleOrProjectPath);
        SKBitmap? source = session.Workspace.WalkSourceBitmap ?? session.Workspace.CleanedPreviewBitmap;
        if (source is null)
        {
            throw new InvalidOperationException("No walk source or cleaned character bitmap is loaded.");
        }

        WalkProjectSettings settings = session.Workspace.WalkSettings;
        GaitProfile activeProfile = (profile ?? settings.GaitProfile ?? GaitProfile.CreateDefault()).Normalized();

        var request = new WalkMeshBakeRequest
        {
            SourceImage = source,
            BoneRig = settings.BoneRig,
            GaitProfile = activeProfile,
            CleanupOptions = session.Workspace.CleanupOptions,
            EyeSockets = settings.EyeSockets,
            EyeTrackingInWalk = settings.EyeTrackingInWalk,
            RequiresBackgroundRemoval = session.Workspace.WalkSourceBitmap is not null
                && settings.RequiresBackgroundRemoval,
            FrameCount = frameCount ?? settings.FrameCount,
            Fps = fps ?? settings.Fps,
            FrameWidth = frameWidth ?? settings.FrameWidth,
            FrameHeight = frameHeight ?? settings.FrameHeight
        };

        WalkBakeResult result = _dispatcher.WalkBaker.BakeFromMesh(request, _cancellationToken);
        if (persistToWorkspace)
        {
            var workspaceCopy = new WalkBakeResult(result.SheetBitmap.Copy(), result.Config);
            session.Workspace.SetBakedWalkSheet(workspaceCopy);
            session.Workspace.WalkSettings = settings with
            {
                BakeMode = WalkBakeMode.MeshBone,
                FrameCount = request.FrameCount,
                Fps = request.Fps,
                FrameWidth = request.FrameWidth,
                FrameHeight = request.FrameHeight,
                GaitProfile = activeProfile,
                GaitParameters = activeProfile.ToParameterDictionary()
            };
        }

        return _dispatcher.RegisterWarmBake(session.HandleId, result);
    }

    public WalkBakeResult GetBake(string bakeId)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        return _dispatcher.ResolveWarmBake(bakeId).BakeResult;
    }

    public IReadOnlyList<WarmBakeHandleSummary> ListBakes()
    {
        _cancellationToken.ThrowIfCancellationRequested();
        return _dispatcher.ListWarmBakes();
    }

    public StudioProjectManifest Save(string handleOrProjectPath)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.ResolveWarmSession(handleOrProjectPath);
        return _dispatcher.ProjectService.SaveProject(
            session.ProjectDirectory,
            session.Workspace,
            session.CharacterId,
            session.DisplayName,
            session.BadgeColorHex);
    }

    public CharacterPackExportResult Export(
        string handleOrProjectPath,
        string outputRoot,
        string? characterId = null,
        string? displayName = null,
        string? badgeColorHex = null)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.ResolveWarmSession(handleOrProjectPath);
        CharacterPackExportResult result = session.Workspace.ExportPack(
            characterId ?? session.CharacterId,
            displayName ?? session.DisplayName,
            outputRoot,
            badgeColorHex ?? session.BadgeColorHex);
        _dispatcher.ProjectService.MarkLatestRunExported(session.ProjectDirectory);
        return result;
    }

    public bool Close(string handleOrProjectPath)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        return _dispatcher.CloseWarmSession(handleOrProjectPath);
    }

    private static WarmHandleSummary ToSummary(WarmProjectSession session)
    {
        return new WarmHandleSummary
        {
            HandleId = session.HandleId,
            ProjectPath = session.ProjectDirectory,
            CharacterId = session.CharacterId,
            DisplayName = session.DisplayName,
            HasRawSource = session.Workspace.RawSourceBitmap is not null,
            HasCleanedPreview = session.Workspace.CleanedPreviewBitmap is not null,
            HasWalkSource = session.Workspace.WalkSourceBitmap is not null,
            HasBakedWalkSheet = session.Workspace.BakedWalkSheet is not null
        };
    }
}
