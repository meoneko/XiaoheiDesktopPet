using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Media.Imaging;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Input;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;

namespace XiaoheiDesktopPet.SettingsUi;

public sealed class SettingsViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly SettingsStore _settings;
    private readonly Func<IReadOnlyList<PetSkin>> _availableSkins;
    private readonly Func<PetSkin> _skinOnScreen;
    private readonly ActivityProgress? _activities;
    private readonly IProcessStarter _processStarter;
    private readonly Action _playAlert;
    private readonly DeskShortcut _deskShortcut;
    private readonly Func<string, BitmapSource?> _skinThumbnailProvider;
    private (string Id, string Name)[] _listedSkins;

    public IReadOnlyList<SettingChoice> Skins { get; private set; }
    public IReadOnlyList<SettingChoice> SoundThemes { get; }
    public IReadOnlyList<SettingChoice> MenuStyles { get; }
    public IReadOnlyList<SettingChoice> StageModes { get; }
    public IReadOnlyList<SettingChoice> DeskLayouts { get; }
    public WardrobeViewModel Wardrobe { get; }
    public IReadOnlyList<SettingChoice> ScreenSpans { get; }
    public IReadOnlyList<SettingChoice> TaskbarPositions { get; }
    public IReadOnlyList<SoundChannelSetting> Channels { get; }
    public AppListSetting TerminalApps { get; }
    public AppListSetting ProtectedApps { get; }
    public AppListSetting PasswordStyleOnlyApps { get; }

    public string? AlertTestBlocker => _settings.Current.AlertSound switch
    {
        { Muted: true } => SettingLabels.AlertIsMuted,
        { Volume: 0 } => SettingLabels.AlertVolumeIsZero,
        _ => null
    };

    public bool CanTestAlert => !IsAlertTestBlocked;

    public bool IsAlertTestBlocked => AlertTestBlocker != null;

    public int MiniCount
    {
        get => _settings.Current.MiniCount;
        set => _settings.Update(settings => settings with { MiniCount = value });
    }

    public string MiniCountText => SettingLabels.MiniCountValue(MiniCount);

    public bool KeyboardReaction
    {
        get => _settings.Current.KeyboardReaction;
        set => _settings.Update(settings => settings with { KeyboardReaction = value });
    }

    public bool ManualShield
    {
        get => _settings.Current.ManualShield;
        set => _settings.Update(settings => settings with { ManualShield = value });
    }

    public bool GameGuard
    {
        get => _settings.Current.GameGuard;
        set => _settings.Update(settings => settings with { GameGuard = value });
    }

    public bool AntiCheatSafeMode
    {
        get => _settings.Current.AntiCheatSafeMode;
        set => _settings.Update(settings => settings with { AntiCheatSafeMode = value });
    }

    public bool DeskLocked
    {
        get => _settings.Current.DeskLocked;
        set => _settings.Update(settings => settings with { DeskLocked = value });
    }

    public bool Knitting
    {
        get => _settings.Current.Knitting;
        set => _settings.Update(settings => settings with { Knitting = value });
    }

    public int DeskZoom
    {
        get => _settings.Current.DeskZoom;
        set => _settings.Update(settings => settings with { DeskZoom = value });
    }

    public string DeskZoomText => SettingLabels.PercentValue(DeskZoom);

    public bool IsDeskShortcutTaken => _deskShortcut.IsTaken;

    public string DataRoot => _settings.DataRoot;

    public string? SaveWarning => _settings.LoadOutcome is FileLoadOutcome.NewerVersion or FileLoadOutcome.Inaccessible
        ? SettingLabels.LoadNotice(_settings.LoadOutcome)
        : null;

    public string? FolderError { get; private set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public SettingsViewModel(
        SettingsStore settings,
        Func<IReadOnlyList<PetSkin>> availableSkins,
        Func<PetSkin> skinOnScreen,
        IProcessStarter processStarter,
        Action playAlert,
        DeskShortcut? deskShortcut = null,
        Func<string, BitmapSource?>? skinThumbnailProvider = null,
        ActivityProgress? activities = null)
    {
        _deskShortcut = deskShortcut ?? new DeskShortcut();
        _deskShortcut.Changed += OnDeskShortcutChanged;
        _playAlert = playAlert;
        _settings = settings;
        _availableSkins = availableSkins;
        _skinOnScreen = skinOnScreen;
        _processStarter = processStarter;
        _skinThumbnailProvider = skinThumbnailProvider ?? (static _ => null);

        _activities = activities;
        Wardrobe = new WardrobeViewModel(settings, skinOnScreen, activities);
        if (activities != null)
        {
            activities.UnlocksChanged += OnUnlocksChanged;
        }

        _listedSkins = ListSkins();
        Skins = BuildSkinChoices();
        SoundThemes = new[]
        {
            Choice(SettingLabels.SoftPop, s => s.SoundTheme == SoundTheme.SoftPop,
                s => s with { SoundTheme = SoundTheme.SoftPop }),
            Choice(SettingLabels.Marimba, s => s.SoundTheme == SoundTheme.Marimba,
                s => s with { SoundTheme = SoundTheme.Marimba }),
            Choice(SettingLabels.CatChirp, s => s.SoundTheme == SoundTheme.CatChirp,
                s => s with { SoundTheme = SoundTheme.CatChirp })
        };
        MenuStyles = new[]
        {
            Choice(SettingLabels.NekoGlassCard, s => s.MenuStyle == BubbleMenuStyle.NekoGlassCard,
                s => s with { MenuStyle = BubbleMenuStyle.NekoGlassCard }),
            Choice(SettingLabels.RadialCatWheel, s => s.MenuStyle == BubbleMenuStyle.RadialCatWheel,
                s => s with { MenuStyle = BubbleMenuStyle.RadialCatWheel })
        };
        StageModes = new[]
        {
            StageModeChoice(SettingLabels.DesktopOnly, StageMode.DesktopOnly),
            StageModeChoice(SettingLabels.DeskOnly, StageMode.DeskOnly),
            StageModeChoice(SettingLabels.DualStage, StageMode.DualStage)
        };
        DeskLayouts = new[]
        {
            DeskLayoutChoice(SettingLabels.DeskLayout65, DeskLayout.Compact65),
            DeskLayoutChoice(SettingLabels.DeskLayout98, DeskLayout.Full98),
            DeskLayoutChoice(SettingLabels.DeskLayout108, DeskLayout.Full108),
            DeskLayoutChoice(SettingLabels.DeskLayoutMacBook, DeskLayout.MacBook)
        };
        ScreenSpans = new[]
        {
            Choice(SettingLabels.AllScreens, s => s.SpanAllScreens, s => s with { SpanAllScreens = true }),
            Choice(SettingLabels.PrimaryScreen, s => !s.SpanAllScreens, s => s with { SpanAllScreens = false })
        };
        TaskbarPositions = new[]
        {
            Choice(SettingLabels.InsideTaskbar, s => s.WalkInsideTaskbar, s => s with { WalkInsideTaskbar = true }),
            Choice(SettingLabels.AboveTaskbar, s => !s.WalkInsideTaskbar, s => s with { WalkInsideTaskbar = false })
        };

        Channels = new[]
        {
            new SoundChannelSetting(
                SettingLabels.TypingChannel,
                () => _settings.Current.TypingSound,
                level => _settings.Update(s => s with { TypingSound = level })),
            new SoundChannelSetting(
                SettingLabels.EffectsChannel,
                () => _settings.Current.EffectsSound,
                level => _settings.Update(s => s with { EffectsSound = level })),
            new SoundChannelSetting(
                SettingLabels.AlertChannel,
                () => _settings.Current.AlertSound,
                level => _settings.Update(s => s with { AlertSound = level }))
        };

        TerminalApps = new AppListSetting(
            SettingLabels.TerminalApps,
            () => _settings.Current.TerminalApps,
            apps => _settings.Update(s => s with { TerminalApps = apps }),
            DefaultApps.Terminals);
        ProtectedApps = new AppListSetting(
            SettingLabels.ProtectedApps,
            () => _settings.Current.ProtectedApps,
            apps => _settings.Update(s => s with { ProtectedApps = apps }),
            DefaultApps.Protected);
        PasswordStyleOnlyApps = new AppListSetting(
            SettingLabels.PasswordStyleOnlyApps,
            () => _settings.Current.PasswordStyleOnlyApps,
            apps => _settings.Update(s => s with { PasswordStyleOnlyApps = apps }),
            DefaultApps.PasswordStyleOnly);

        _settings.Changed += OnSettingsChanged;
    }

    public void ClearActivities() => _activities?.Clear();

    public void TestAlert()
    {
        if (CanTestAlert)
        {
            _playAlert();
        }
    }

    // Editing a sprite also reports a pack change; rebuilding then would move the keyboard focus.
    public void RefreshSkins()
    {
        Wardrobe.Refresh();
        (string Id, string Name)[] skins = ListSkins();
        if (skins.SequenceEqual(_listedSkins))
        {
            RefreshChoices(Skins);
            return;
        }

        _listedSkins = skins;
        Skins = BuildSkinChoices();
        Announce(nameof(Skins));
    }

    public void OpenDataFolder()
    {
        FolderError = null;
        try
        {
            Directory.CreateDirectory(DataRoot);
            _processStarter.Start(new ProcessStartInfo { FileName = DataRoot, UseShellExecute = true });
        }
        catch (Exception)
        {
            FolderError = "Không mở được thư mục dữ liệu.";
        }

        Announce(nameof(FolderError));
    }

    public PetSkin? FindSkinByName(string name)
    {
        return _availableSkins().FirstOrDefault(skin => string.Equals(skin.Name, name, StringComparison.Ordinal));
    }

    public BitmapSource? ResolveSkinThumbnail(string skinId) => _skinThumbnailProvider(skinId);

    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _deskShortcut.Changed -= OnDeskShortcutChanged;
        if (_activities != null)
        {
            _activities.UnlocksChanged -= OnUnlocksChanged;
        }
    }

    private void OnUnlocksChanged(IReadOnlyList<WardrobeItem> earned) => Wardrobe.RefreshOffer();

    private void OnDeskShortcutChanged() => Announce(nameof(IsDeskShortcutTaken));

    private (string Id, string Name)[] ListSkins()
    {
        return _availableSkins().Select(skin => (skin.Id, skin.Name)).ToArray();
    }

    private IReadOnlyList<SettingChoice> BuildSkinChoices()
    {
        return _listedSkins
            .Select(skin => new SettingChoice(
                skin.Name,
                () => _skinOnScreen().Id == skin.Id,
                () => _settings.Update(settings => settings with { SkinId = skin.Id })))
            .ToArray();
    }

    private SettingChoice Choice(
        string label, Func<PetSettings, bool> isChosen, Func<PetSettings, PetSettings> change)
    {
        return new SettingChoice(label, () => isChosen(_settings.Current), () => _settings.Update(change));
    }

    private SettingChoice StageModeChoice(string label, StageMode mode)
        => Choice(label, s => s.StageMode == mode, s => s with { StageMode = mode });

    private SettingChoice DeskLayoutChoice(string label, DeskLayout layout)
        => Choice(label, s => s.DeskLayout == layout, s => s with { DeskLayout = layout });

    private void OnSettingsChanged(PetSettings previous, PetSettings current)
    {
        Announce(nameof(MiniCount));
        Announce(nameof(MiniCountText));
        Announce(nameof(CanTestAlert));
        Announce(nameof(IsAlertTestBlocked));
        Announce(nameof(AlertTestBlocker));
        foreach (SoundChannelSetting channel in Channels)
        {
            channel.Refresh();
        }
        Announce(nameof(DeskLocked));
        Announce(nameof(Knitting));
        Announce(nameof(DeskZoom));
        Announce(nameof(DeskZoomText));
        Announce(nameof(KeyboardReaction));
        Announce(nameof(ManualShield));
        Announce(nameof(GameGuard));
        Announce(nameof(AntiCheatSafeMode));
        TerminalApps.Refresh();
        ProtectedApps.Refresh();
        PasswordStyleOnlyApps.Refresh();

        Wardrobe.Refresh();
        RefreshChoices(
            Skins.Concat(SoundThemes).Concat(MenuStyles).Concat(ScreenSpans).Concat(TaskbarPositions).Concat(StageModes)
                .Concat(DeskLayouts));
    }

    private static void RefreshChoices(IEnumerable<SettingChoice> choices)
    {
        foreach (SettingChoice choice in choices.ToArray())
        {
            choice.Refresh();
        }
    }

    private void Announce(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
