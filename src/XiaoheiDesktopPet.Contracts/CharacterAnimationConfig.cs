namespace XiaoheiDesktopPet.Contracts;

/// <summary>
/// Top-level character animation and identity metadata serialized in anim.json.
/// </summary>
public sealed class CharacterAnimationConfig
{
    public string CharacterId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string BadgeColorHex { get; init; } = "#1E1D23";
    public WalkSheetConfig? WalkSheet { get; init; }
}
