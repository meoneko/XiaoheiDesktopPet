namespace XiaoheiDesktopPet.Settings;

public sealed record WardrobeItem(
    string Id,
    WardrobeSlot Slot,
    string Name,
    EarnedBy EarnedBy = EarnedBy.Nothing,
    string? LeftOutForSkin = null)
{
    public bool IsOfferedTo(string skinId) => !string.Equals(skinId, LeftOutForSkin, StringComparison.OrdinalIgnoreCase);
}
