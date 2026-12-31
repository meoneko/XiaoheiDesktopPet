namespace XiaoheiDesktopPet.Settings;

// The ids are the ones the 3D cat's engine draws.
public static class WardrobeCatalog
{
    // Its tall ears go through the wider hats.
    private const string TallEaredSkin = "xiaohei";

    public static IReadOnlyList<WardrobeItem> Items { get; } = new WardrobeItem[]
    {
        new("witch-hat", WardrobeSlot.Head, "Mũ phù thủy", LeftOutForSkin: TallEaredSkin),
        new("beret", WardrobeSlot.Head, "Mũ nồi kem", LeftOutForSkin: TallEaredSkin),
        new("sprout", WardrobeSlot.Head, "Mầm cây may mắn"),
        new("halo", WardrobeSlot.Head, "Hào quang", LeftOutForSkin: TallEaredSkin),
        new("straw-hat", WardrobeSlot.Head, "Mũ cói", LeftOutForSkin: TallEaredSkin),
        new("chef-hat", WardrobeSlot.Head, "Mũ đầu bếp"),
        new("bucket-hat", WardrobeSlot.Head, "Mũ tai bèo", LeftOutForSkin: TallEaredSkin),
        new("santa-hat", WardrobeSlot.Head, "Mũ len Giáng sinh", EarnedBy.KnittingHat),
        new("gold-crown", WardrobeSlot.Head, "Vương miện vàng", EarnedBy.FishingGoldCrown),
        new("diamond-crown", WardrobeSlot.Head, "Vương miện kim cương", EarnedBy.FishingDiamondCrown),
        new("pixel-shades", WardrobeSlot.Face, "Kính đen pixel"),
        new("round-glasses", WardrobeSlot.Face, "Kính tròn gọng vàng"),
        new("red-bowtie", WardrobeSlot.Neck, "Nơ cổ nhung"),
        new("christmas-scarf", WardrobeSlot.Neck, "Khăn len đỏ", EarnedBy.KnittingScarf),
        new("headphones", WardrobeSlot.Headset, "Tai nghe chơi game")
    };

    public static IEnumerable<WardrobeItem> For(string skinId, WardrobeSlot slot)
        => Items.Where(item => (item.Slot == slot) && item.IsOfferedTo(skinId));

    public static bool IsLocked(WardrobeItem item, ActivityProgress? activities)
        => (item.EarnedBy != EarnedBy.Nothing) && !(activities?.HasEarned(item) ?? false);

    // A settings file may name anything, so only what this cat may wear comes through.
    public static Outfit Worn(string skinId, Outfit stored, ActivityProgress? activities)
        => Enum.GetValues<WardrobeSlot>().Aggregate(
            new Outfit(),
            (worn, slot) => worn.Wearing(
                slot,
                For(skinId, slot).FirstOrDefault(item => (item.Id == stored[slot]) && !IsLocked(item, activities))?.Id));
}
