namespace XiaoheiPetStudio.Models;

/// <summary>
/// Summary of an existing character pack loaded into <see cref="Services.StudioWorkspaceService"/>.
/// </summary>
public sealed class LoadedCharacterPackInfo
{
    public string CharacterId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string BadgeColorHex { get; init; } = CharacterPackExportRequest.DefaultBadgeColorHex;
    public string OutputRootDirectory { get; init; } = string.Empty;
    public int LoadedPartCount { get; init; }
    public bool LoadedWalkSheet { get; init; }
}
