using XiaoheiDesktopPet.Contracts;

namespace XiaoheiDesktopPet.Characters;

/// <summary>
/// Lightweight metadata for a valid character pack discovered on disk without decoding its bitmaps.
/// </summary>
public sealed class DiscoveredCharacterPack
{
    public string CharacterId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string BadgeColorHex { get; init; } = "#1E1D23";
    public string PackDirectory { get; init; } = string.Empty;
    public CharacterRigConfig Rig { get; init; } = new();
    public CharacterAnimationConfig? Animation { get; init; }
}
