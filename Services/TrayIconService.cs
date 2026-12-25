using System.Drawing;
using System.Drawing.Drawing2D;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.UI;
using static XiaoheiDesktopPet.UI.VectorIcons;
using WinForms = System.Windows.Forms;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Windows System Tray icon and context menu for quick control of taskbar stance,
/// bubble menu, skins, sound, keyboard reactions, formations, pet count, and exiting cleanly.
/// </summary>
public sealed class TrayIconService : ITrayIcon
{
    private const int NoticeMilliseconds = 8000;
    private const string Tooltip = "Xiaohei Desktop Pet (Chuột phải mèo để mở menu)";

    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly WinForms.ContextMenuStrip _contextMenu;
    private readonly PetWorld _world;
    private readonly SettingsStore _settings;
    private readonly Action _openBubbleMenu;
    private readonly Action _openSettings;
    private readonly Action _toggleVisibility;
    private readonly Action _exitApp;
    private readonly Action? _openPetStudio;
    private readonly List<(WinForms.ToolStripMenuItem Item, Func<PetSettings, bool> IsChosen)> _settingItems = new();
    private WinForms.ToolStripMenuItem? _skinsMenuItem;
    private bool _disposed;

    public bool IsMenuOpen => _contextMenu.Visible;

    public TrayIconService(
        PetWorld world,
        SettingsStore settings,
        Action openBubbleMenu,
        Action openSettings,
        Action toggleVisibility,
        Action exitApp,
        Action? openPetStudio = null)
    {
        _world = world;
        _settings = settings;
        _openBubbleMenu = openBubbleMenu;
        _openSettings = openSettings;
        _toggleVisibility = toggleVisibility;
        _exitApp = exitApp;
        _openPetStudio = openPetStudio;

        _contextMenu = BuildContextMenu();
        TrayMenuIcons.Apply(_contextMenu);
        _contextMenu.Opening += (_, _) =>
        {
            SyncMenuChecks();
            TrayMenuIcons.Apply(_contextMenu);
        };

        _notifyIcon = new WinForms.NotifyIcon
        {
            Icon = CreateCuteCatTrayIcon(),
            Text = Tooltip,
            Visible = true,
            ContextMenuStrip = _contextMenu
        };

        _notifyIcon.DoubleClick += (_, _) => _toggleVisibility();
    }

    public void ShowNotice(string message)
    {
        _notifyIcon.ShowBalloonTip(NoticeMilliseconds, "Xiaohei Desktop Pet", message, WinForms.ToolTipIcon.Warning);
    }

    public void ShowShield(string? reason)
    {
        _notifyIcon.Text = reason == null ? Tooltip : $"Xiaohei Desktop Pet - {reason}";
    }

    private WinForms.ContextMenuStrip BuildContextMenu()
    {
        // Without its own column a tick is hidden behind the item's icon.
        var menu = new WinForms.ContextMenuStrip { ShowCheckMargin = true };

        menu.Items.Add("Mở menu bong bóng", null, (_, _) => RunUi(_openBubbleMenu)).Tag = IconCard;
        menu.Items.Add(SettingLabels.Settings, null, (_, _) => _openSettings()).Tag = IconSettings;

        // Bubble menu layout style switcher
        var menuStyleItem = new WinForms.ToolStripMenuItem(SettingLabels.MenuStyle) { Tag = IconWheel };
        menuStyleItem.DropDownItems.Add(SettingItem(
            SettingLabels.NekoGlassCard,
            s => s.MenuStyle == BubbleMenuStyle.NekoGlassCard,
            s => s with { MenuStyle = BubbleMenuStyle.NekoGlassCard }));
        menuStyleItem.DropDownItems.Add(SettingItem(
            SettingLabels.RadialCatWheel,
            s => s.MenuStyle == BubbleMenuStyle.RadialCatWheel,
            s => s with { MenuStyle = BubbleMenuStyle.RadialCatWheel }));
        menu.Items.Add(menuStyleItem);

        // Multi-monitor span mode
        var monitorItem = new WinForms.ToolStripMenuItem(SettingLabels.ScreenSpan) { Tag = IconMonitor };
        monitorItem.DropDownItems.Add(SettingItem(
            SettingLabels.AllScreens, s => s.SpanAllScreens, s => s with { SpanAllScreens = true }));
        monitorItem.DropDownItems.Add(SettingItem(
            SettingLabels.PrimaryScreen, s => !s.SpanAllScreens, s => s with { SpanAllScreens = false }));
        menu.Items.Add(monitorItem);

        menu.Items.Add(new WinForms.ToolStripSeparator());

        // Taskbar placement mode
        var taskbarModeItem = new WinForms.ToolStripMenuItem(SettingLabels.TaskbarPosition) { Tag = IconPin };
        taskbarModeItem.DropDownItems.Add(SettingItem(
            SettingLabels.InsideTaskbar, s => s.WalkInsideTaskbar, s => s with { WalkInsideTaskbar = true }));
        taskbarModeItem.DropDownItems.Add(SettingItem(
            SettingLabels.AboveTaskbar, s => !s.WalkInsideTaskbar, s => s with { WalkInsideTaskbar = false }));
        menu.Items.Add(taskbarModeItem);

        // Tricks & Formations
        var tricksItem = new WinForms.ToolStripMenuItem("Biến trò / Đội hình") { Tag = IconSpark };
        void AddTrick(string icon, string text, Action trick)
        {
            tricksItem.DropDownItems.Add(text, null, (_, _) => RunUi(trick)).Tag = icon;
        }

        AddTrick(IconTower, "Xếp tháp trên đầu", () => _world.SetFormation(FormationMode.TowerStack));
        AddTrick(IconBowling, "Chơi Bowling", () => _world.SetFormation(FormationMode.BowlingGame));
        AddTrick(IconParade, "Xếp hàng diễu hành", () => _world.SetFormation(FormationMode.ParadeLine));
        AddTrick(IconOrbit, "Vòng tròn quỹ đạo", () => _world.SetFormation(FormationMode.OrbitRing));
        AddTrick(IconEye, "Ló đầu trốn tìm", () => _world.SetFormation(FormationMode.PeekSquad));
        AddTrick(IconSpark, "Hợp thể khổng lồ", () => _world.SetFormation(FormationMode.MegaMerged));
        AddTrick(IconLeaf, "Thả tự do", () => _world.SetFormation(FormationMode.FreeRoam));
        AddTrick(IconMoon, "Ngủ trưa", () => _world.TriggerNapTime());
        menu.Items.Add(tricksItem);

        // Skins (populated dynamically so newly dropped character packs appear without restarting)
        _skinsMenuItem = new WinForms.ToolStripMenuItem(SettingLabels.Skin) { Tag = IconPalette };
        RebuildSkinsSubMenu();
        menu.Items.Add(_skinsMenuItem);

        // Pet Count (3 - 12)
        var countItem = new WinForms.ToolStripMenuItem(SettingLabels.MiniCount) { Tag = IconPaw };
        for (int c = PetSettings.MinMiniCount; c <= PetSettings.MaxMiniCount; c++)
        {
            int count = c;
            countItem.DropDownItems.Add(SettingItem(
                SettingLabels.MiniCountValue(count), s => s.MiniCount == count, s => s with { MiniCount = count }));
        }
        menu.Items.Add(countItem);

        // Sound Theme
        var soundItem = new WinForms.ToolStripMenuItem(SettingLabels.TraySound.Replace("&", "&&")) { Tag = IconSpeaker };
        soundItem.DropDownItems.Add(SoundThemeItem(SettingLabels.SoftPop, SoundTheme.SoftPop));
        soundItem.DropDownItems.Add(SoundThemeItem(SettingLabels.Marimba, SoundTheme.Marimba));
        soundItem.DropDownItems.Add(SoundThemeItem(SettingLabels.CatChirp, SoundTheme.CatChirp));
        soundItem.DropDownItems.Add(SettingItem(
            SettingLabels.MuteTypingAndEffects.Replace("&", "&&"),
            s => s.TypingAndEffectsMuted,
            s => s.WithTypingAndEffectsMuted(true)));
        menu.Items.Add(soundItem);

        // Keyboard reaction toggle
        WinForms.ToolStripMenuItem keyboardItem = SettingItem(
            SettingLabels.KeyboardReaction,
            s => s.KeyboardReaction,
            s => s with { KeyboardReaction = !s.KeyboardReaction });
        keyboardItem.Tag = IconKeyboard;
        menu.Items.Add(keyboardItem);

        WinForms.ToolStripMenuItem shieldItem = SettingItem(
            SettingLabels.ManualShield,
            s => s.ManualShield,
            s => s with { ManualShield = !s.ManualShield });
        shieldItem.Tag = IconEye;
        menu.Items.Add(shieldItem);

        menu.Items.Add(new WinForms.ToolStripSeparator());
        if (_openPetStudio != null)
        {
            menu.Items.Add("Mở XiaoheiPetStudio", null, (_, _) => RunUi(_openPetStudio)).Tag = IconPalette;
        }

        menu.Items.Add("Gọi tất cả về", null, (_, _) => RunUi(() => _world.RecallAll())).Tag = IconRecall;
        menu.Items.Add("Ẩn / Hiện thú cưng", null, (_, _) => _toggleVisibility()).Tag = IconEye;
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Thoát", null, (_, _) => _exitApp()).Tag = IconClose;

        SyncMenuChecks();
        return menu;
    }

    private void SyncMenuChecks()
    {
        PetSettings settings = _settings.Current;
        foreach ((WinForms.ToolStripMenuItem item, Func<PetSettings, bool> isChosen) in _settingItems)
        {
            item.Checked = isChosen(settings);
        }

        RebuildSkinsSubMenu();
    }

    private void RebuildSkinsSubMenu()
    {
        if (_skinsMenuItem == null)
        {
            return;
        }

        SpritePackLoader.RefreshSkins();
        _skinsMenuItem.DropDownItems.Clear();

        IReadOnlyList<PetSkin> skins = SpritePackLoader.Skins;
        for (int i = 0; i < skins.Count; i++)
        {
            PetSkin skin = skins[i];
            void Select() => _settings.Update(s => s with { SkinId = skin.Id });
            var item = new WinForms.ToolStripMenuItem(skin.Name, null, (_, _) => RunUi(Select))
            {
                Checked = i == _world.CurrentSkinIndex
            };
            _skinsMenuItem.DropDownItems.Add(item);
        }
    }

    // While muted no theme is ticked: in this menu mute is one of the sound choices.
    private WinForms.ToolStripMenuItem SoundThemeItem(string text, SoundTheme theme)
    {
        return SettingItem(
            text,
            s => !s.TypingAndEffectsMuted && (s.SoundTheme == theme),
            s => s.WithTypingAndEffectsMuted(false) with { SoundTheme = theme });
    }

    private WinForms.ToolStripMenuItem SettingItem(
        string text, Func<PetSettings, bool> isChosen, Func<PetSettings, PetSettings> change)
    {
        var item = new WinForms.ToolStripMenuItem(text, null, (_, _) => RunUi(() => _settings.Update(change)));
        _settingItems.Add((item, isChosen));
        return item;
    }

    private static void RunUi(Action action)
    {
        Application.Current?.Dispatcher.BeginInvoke(action);
    }

    private static Icon CreateCuteCatTrayIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(System.Drawing.Color.Transparent);

            using var dark = new SolidBrush(System.Drawing.Color.FromArgb(26, 24, 30));
            using var white = new SolidBrush(System.Drawing.Color.White);

            g.FillPolygon(dark, new[] { new PointF(4, 14), new PointF(7, 3), new PointF(14, 10) });
            g.FillPolygon(dark, new[] { new PointF(28, 14), new PointF(25, 3), new PointF(18, 10) });
            g.FillEllipse(dark, 3, 7, 26, 22);
            g.FillEllipse(white, 7, 13, 8, 10);
            g.FillEllipse(white, 17, 13, 8, 10);
            g.FillEllipse(dark, 9, 15, 5, 7);
            g.FillEllipse(dark, 19, 15, 5, 7);
        }

        IntPtr hIcon = bmp.GetHicon();
        return Icon.FromHandle(hIcon);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        TrayMenuIcons.Release(_contextMenu);
        _contextMenu.Dispose();
        _disposed = true;
    }
}
