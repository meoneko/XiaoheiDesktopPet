namespace XiaoheiDesktopPet.Settings;

// A locked item is earned by an activity that does not exist yet.
public sealed record WardrobeItem(
    string Id,
    WardrobeSlot Slot,
    string Name,
    bool IsLocked = false,
    string? LeftOutForSkin = null)
{
    public bool IsOfferedTo(string skinId) => !string.Equals(skinId, LeftOutForSkin, StringComparison.OrdinalIgnoreCase);
}
