using XiaoheiDesktopPet.Audio;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Input;
using XiaoheiDesktopPet.World;

namespace XiaoheiDesktopPet.Settings;

public sealed record PetSettings
{
    public const int MinMiniCount = 3;
    public const int MaxMiniCount = 12;
    public const int DefaultMiniCount = 6;
    public const string DefaultSkinId = "xiaohei";
    public const int DefaultCompanionPort = 27420;
    public const int MinCompanionPort = 1024;
    public const int MaxCompanionPort = 65535;

    public string SkinId { get; init; } = DefaultSkinId;
    public int MiniCount { get; init; } = DefaultMiniCount;
    public SoundTheme SoundTheme { get; init; } = SoundTheme.SoftPop;
    public SoundLevel TypingSound { get; init; } = new();
    public SoundLevel EffectsSound { get; init; } = new();
    public SoundLevel AlertSound { get; init; } = new();
    public bool KeyboardReaction { get; init; } = true;
    public StageMode StageMode { get; init; } = StageMode.DesktopOnly;
    public bool HasDesktopStage => StageMode != StageMode.DeskOnly;
    public bool HasDeskStage => StageMode != StageMode.DesktopOnly;
    public bool DeskLocked { get; init; }
    public bool Knitting { get; init; }
    public PetSettings WithDeskLockToggled() => this with { DeskLocked = !DeskLocked };
    public OutfitList Outfits { get; init; } = OutfitList.Empty;
    public int DeskZoom { get; init; } = DeskPlacement.FullZoom;
    public DeskLayout DeskLayout { get; init; }
    // Null until the user first drags the Desk Stage.
    public DeskPlace? DeskPlace { get; init; }
    public BubbleMenuStyle MenuStyle { get; init; } = BubbleMenuStyle.NekoGlassCard;
    public bool SpanAllScreens { get; init; } = true;
    public bool WalkInsideTaskbar { get; init; } = true;
    public bool ManualShield { get; init; }
    public bool GameGuard { get; init; } = true;
    public bool AntiCheatSafeMode { get; init; }
    public bool CompanionServer { get; init; }
    public int CompanionPort { get; init; } = DefaultCompanionPort;
    public bool CompanionFinishedChime { get; init; } = true;
    public AppList TerminalApps { get; init; } = DefaultApps.Terminals;
    public AppList ProtectedApps { get; init; } = DefaultApps.Protected;
    public AppList PasswordStyleOnlyApps { get; init; } = DefaultApps.PasswordStyleOnly;

    public static bool IsCompanionPort(int port) => port is >= MinCompanionPort and <= MaxCompanionPort;

    public bool TypingAndEffectsMuted => TypingSound.Muted && EffectsSound.Muted;

    public PetSettings WithTypingAndEffectsMuted(bool muted) => this with
    {
        TypingSound = TypingSound with { Muted = muted },
        EffectsSound = EffectsSound with { Muted = muted }
    };
}
