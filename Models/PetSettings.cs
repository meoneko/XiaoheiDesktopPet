namespace XiaoheiDesktopPet.Models;

public sealed record PetSettings
{
    public const int MinMiniCount = 3;
    public const int MaxMiniCount = 12;
    public const int DefaultMiniCount = 6;
    public const string DefaultSkinId = "xiaohei";

    public string SkinId { get; init; } = DefaultSkinId;
    public int MiniCount { get; init; } = DefaultMiniCount;
    public SoundTheme SoundTheme { get; init; } = SoundTheme.SoftPop;
    public bool Muted { get; init; }
    public bool KeyboardReaction { get; init; } = true;
    public BubbleMenuStyle MenuStyle { get; init; } = BubbleMenuStyle.NekoGlassCard;
    public bool SpanAllScreens { get; init; } = true;
    public bool WalkInsideTaskbar { get; init; } = true;
}
