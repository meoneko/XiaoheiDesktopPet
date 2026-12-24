using System;
using System.Collections.Generic;
using System.Threading;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Preview handle (<c>Preview</c>) exposed to Roslyn Code Mode scripts for rendering
/// Run Artifacts (Dark + Light Contact Sheets, Diagnostic Overlays, GIFs, and metrics).
/// </summary>
public sealed class PreviewCodeHandle
{
    private readonly StudioHostDispatcher _dispatcher;
    private readonly CancellationToken _cancellationToken;

    public PreviewCodeHandle(StudioHostDispatcher dispatcher, CancellationToken cancellationToken)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _cancellationToken = cancellationToken;
    }

    public RunArtifactResult RenderContactSheet(
        string handleOrProjectPath,
        PreviewAnimationState state = PreviewAnimationState.Idle,
        int frames = RunArtifactRequest.DefaultFrameCount,
        int fps = RunArtifactRequest.DefaultFps,
        int width = RunArtifactRequest.DefaultFrameWidth,
        int height = RunArtifactRequest.DefaultFrameHeight,
        string? label = null,
        bool pin = false)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.ResolveWarmSession(handleOrProjectPath);

        var request = new RunArtifactRequest
        {
            State = state,
            FrameCount = frames,
            Fps = fps,
            FrameWidth = width,
            FrameHeight = height,
            Label = label,
            IsPinned = pin,
            Kind = "preview"
        };

        return _dispatcher.PreviewService.GenerateRunArtifact(
            session.Workspace,
            request,
            session.ProjectDirectory,
            standaloneRunDirectory: null,
            _cancellationToken);
    }

    public string? RenderDiagnosticOverlay(
        string handleOrProjectPath,
        PreviewAnimationState state = PreviewAnimationState.Walk,
        string? label = null)
    {
        RunArtifactResult result = RenderContactSheet(
            handleOrProjectPath,
            state: state,
            frames: 4,
            fps: 8,
            width: 128,
            height: 128,
            label: label ?? "diagnostic",
            pin: false);
        return result.DiagnosticOverlayPath;
    }

    public IReadOnlyList<RunArtifactManifest> ListRuns(string handleOrProjectPath)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.ResolveWarmSession(handleOrProjectPath);
        return _dispatcher.ProjectService.ListRuns(session.ProjectDirectory);
    }
}
