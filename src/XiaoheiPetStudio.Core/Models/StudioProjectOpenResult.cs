namespace XiaoheiPetStudio.Models;

/// <summary>
/// Result returned when opening a persisted Studio Project into a <see cref="Services.StudioWorkspaceService"/>.
/// </summary>
public sealed class StudioProjectOpenResult
{
    public string ProjectDirectory { get; init; } = string.Empty;
    public StudioProjectManifest Manifest { get; init; } = new();
    public int LoadedPartOverrideCount { get; init; }
    public bool HasRawSource { get; init; }
    public bool HasWalkSource { get; init; }
}
