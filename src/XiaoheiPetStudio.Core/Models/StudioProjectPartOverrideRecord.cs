namespace XiaoheiPetStudio.Models;

/// <summary>
/// Persisted metadata for an imported part override stored inside a Studio Project.
/// </summary>
public sealed class StudioProjectPartOverrideRecord
{
    public CharacterPartKind Kind { get; init; }
    public string RelativePath { get; init; } = string.Empty;
    public string OriginalFileName { get; init; } = string.Empty;
    public bool RequiresBackgroundRemoval { get; init; }
}
