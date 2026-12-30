namespace XiaoheiDesktopPet.Settings;

public sealed record Outfit(string? Head = null, string? Face = null, string? Neck = null, string? Headset = null)
{
    public string? this[WardrobeSlot slot] => slot switch
    {
        WardrobeSlot.Head => Head,
        WardrobeSlot.Face => Face,
        WardrobeSlot.Neck => Neck,
        _ => Headset
    };

    public Outfit Wearing(WardrobeSlot slot, string? item) => slot switch
    {
        WardrobeSlot.Head => this with { Head = item },
        WardrobeSlot.Face => this with { Face = item },
        WardrobeSlot.Neck => this with { Neck = item },
        _ => this with { Headset = item }
    };
}
