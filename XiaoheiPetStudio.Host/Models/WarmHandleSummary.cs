namespace XiaoheiPetStudio.Host.Models;

/// <summary>
/// Summary of a warm in-memory <see cref="WarmProjectSession"/> exposed to Code Mode scripts.
/// </summary>
public sealed record WarmHandleSummary
{
    public required string HandleId { get; init; }
    public required string ProjectPath { get; init; }
    public required string CharacterId { get; init; }
    public required string DisplayName { get; init; }
    public bool HasRawSource { get; init; }
    public bool HasCleanedPreview { get; init; }
    public bool HasWalkSource { get; init; }
    public bool HasBakedWalkSheet { get; init; }
}
