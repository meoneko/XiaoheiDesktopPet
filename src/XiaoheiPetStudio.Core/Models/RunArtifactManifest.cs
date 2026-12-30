using System;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Persisted metadata (<c>run.json</c>) for a single Run Artifact bundle inside a Studio Project's <c>runs</c> folder.
/// </summary>
public sealed record RunArtifactManifest
{
    public const string FileName = "run.json";
    public const string DefaultKind = "preview";

    public string RunId { get; init; } = string.Empty;
    public DateTimeOffset CreatedUtc { get; init; }
    public string Kind { get; init; } = DefaultKind;
    public string? Label { get; init; }
    public bool IsPinned { get; init; }
    public bool IsExported { get; init; }
    public string? ContactSheetRelativePath { get; init; }
    public string? DiagnosticOverlayRelativePath { get; init; }
    public string? AnimatedPreviewRelativePath { get; init; }
    public string? MetricsRelativePath { get; init; }
}
