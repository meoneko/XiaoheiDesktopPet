using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Output paths and compact metrics returned after generating a Run Artifact bundle.
/// </summary>
public sealed class RunArtifactResult
{
    public string RunId { get; init; } = string.Empty;
    public string RunDirectory { get; init; } = string.Empty;
    public string ContactSheetPath { get; init; } = string.Empty;
    public string? DiagnosticOverlayPath { get; init; }
    public string AnimatedPreviewPath { get; init; } = string.Empty;
    public string MetricsPath { get; init; } = string.Empty;
    public RunArtifactManifest Manifest { get; init; } = new();
    public PreviewMetricsReport Metrics { get; init; } = new();
}
