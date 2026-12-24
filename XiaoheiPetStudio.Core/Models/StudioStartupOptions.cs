namespace XiaoheiPetStudio.Models;

/// <summary>
/// Parsed command-line startup options for XiaoheiPetStudio.
/// </summary>
public sealed class StudioStartupOptions
{
    public string? CharacterDirectory { get; init; }
    public string? ProjectDirectory { get; init; }
}
