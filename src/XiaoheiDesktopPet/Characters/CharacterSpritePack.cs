using System.Windows.Media.Imaging;
using XiaoheiDesktopPet.Contracts;

namespace XiaoheiDesktopPet.Characters;

/// <summary>
/// Holds Taskbar-decoded transparent PNG puppet layers and special-state sprites for a character pack.
/// </summary>
public sealed class CharacterSpritePack
{
    public string SkinId { get; init; } = string.Empty;
    public CharacterRigConfig Rig { get; init; } = new();
    public CharacterAnimationConfig? Animation { get; init; }

    // Articulated 60fps puppet layers
    public BitmapSource? MainBody { get; init; }
    public BitmapSource? MainHead { get; init; }
    public BitmapSource? MainHeadCore { get; init; }
    public BitmapSource? MainEarLeft { get; init; }
    public BitmapSource? MainEarRight { get; init; }
    public BitmapSource? MainTail { get; init; }
    public BitmapSource? MiniRigBase { get; init; }

    // Full-pose sprites and walk assets
    public BitmapSource? MainIdle { get; init; }
    public BitmapSource? WalkSheetBitmap { get; init; }
    public IReadOnlyList<BitmapSource> WalkSheetFrames { get; init; } = Array.Empty<BitmapSource>();
    public IReadOnlyList<BitmapSource> MainWalkFrames { get; init; } = Array.Empty<BitmapSource>();
    public BitmapSource? MainSleep { get; init; }
    public BitmapSource? MainFly { get; init; }

    public BitmapSource? MiniIdle { get; init; }
    public BitmapSource? MiniHappy { get; init; }
    public BitmapSource? MiniSleep { get; init; }
    public BitmapSource? MiniFly { get; init; }

    public bool HasMainPuppet => (MainBody != null) && ((MainHead != null) || (MainHeadCore != null));
    public bool HasSeparatedEars => (MainHeadCore != null) && (MainEarLeft != null) && (MainEarRight != null);
    public bool HasMain => HasMainPuppet || (MainIdle != null);
    public bool HasMiniPuppet => MiniRigBase != null;
    public bool HasMini => HasMiniPuppet || (MiniIdle != null);
}
