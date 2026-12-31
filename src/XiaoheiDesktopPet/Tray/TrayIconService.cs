using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.Theme;
using XiaoheiDesktopPet.World;
using static XiaoheiDesktopPet.Theme.VectorIcons;
using WinForms = System.Windows.Forms;

namespace XiaoheiDesktopPet.Tray;

/// <summary>
/// Windows System Tray icon and compact Fluent context menu for quick control of
/// pet visibility, formations, skins, privacy shield, safe mode, mute, and settings.
/// </summary>
public sealed class TrayIconService : ITrayIcon
{
    private const int NoticeMilliseconds = 8000;
    private const string HidePetLabel = "Ẩn thú cưng";
    private const string ShowPetLabel = "Hiện thú cưng";
    private const string Tooltip = "Xiaohei Desktop Pet (Chuột phải mèo để mở menu)";
    private const string SafeModeTooltip = "Xiaohei Desktop Pet - " + SettingLabels.SafeMode + " đang bật";
    private static readonly WinForms.Padding MenuItemPadding = new(8, 5, 12, 5);
    private static readonly WinForms.Padding MenuPadding = new(4);

    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly WinForms.ContextMenuStrip _contextMenu;
    private readonly PetWorld _world;
    private readonly SettingsStore _settings;
    private readonly Action _openBubbleMenu;
    private readonly Action _openSettings;
    private readonly Action _toggleVisibility;
    private readonly Action _exitApp;
    private readonly Action? _openPetStudio;
    private readonly Func<bool>? _isPetVisible;
    private readonly ActivityArbiter _arbiter;
    private WinForms.ToolStripMenuItem? _activityItem;
    private readonly List<(WinForms.ToolStripMenuItem Item, Func<PetSettings, bool> IsChosen)> _settingItems = new();
    private readonly List<WinForms.ToolStripItem> _petItems = new();
    private WinForms.ToolStripItem? _lockDeskItem;
    private readonly Icon _petIcon = CreateIcon(isSafeMode: false);
    private readonly Icon _safeModeIcon = CreateIcon(isSafeMode: true);
    private string? _shieldReason;
    private bool _isSafeMode;
    private WinForms.ToolStripMenuItem? _visibilityItem;
    private WinForms.ToolStripMenuItem? _skinsMenuItem;
    private string? _noticeLink;
    private Font? _boldFont;
    private bool _disposed;

    public bool IsMenuOpen => _contextMenu.Visible;
    public WinForms.ContextMenuStrip ContextMenu => _contextMenu;

    public TrayIconService(
        PetWorld world,
        SettingsStore settings,
        Action openBubbleMenu,
        Action openSettings,
        Action toggleVisibility,
        Action exitApp,
        Action? openPetStudio = null,
        Func<bool>? isPetVisible = null,
        ActivityArbiter? arbiter = null)
    {
        _arbiter = arbiter ?? new ActivityArbiter(settings);
        _world = world;
        _settings = settings;
        _openBubbleMenu = openBubbleMenu;
        _openSettings = openSettings;
        _toggleVisibility = toggleVisibility;
        _exitApp = exitApp;
        _openPetStudio = openPetStudio;
        _isPetVisible = isPetVisible;

        _contextMenu = BuildContextMenu();
        RefreshMenuState();
        _contextMenu.Opening += (_, _) => RefreshMenuState();

        _notifyIcon = new WinForms.NotifyIcon
        {
            Icon = _petIcon,
            Text = Tooltip,
            Visible = true,
            ContextMenuStrip = _contextMenu
        };

        _notifyIcon.DoubleClick += (_, _) => _toggleVisibility();
        _notifyIcon.BalloonTipClicked += (_, _) => OpenNoticeLink();
    }

    public void RefreshMenuState()
    {
        ApplyTheme();
        SyncMenuChecks();
        TrayMenuIcons.Apply(_contextMenu);
    }

    private void ApplyTheme()
    {
        FluentThemePalette palette = FluentThemePalette.ResolveCurrent();
        var renderer = new FluentTrayRenderer(palette);
        _contextMenu.Renderer = renderer;
        _contextMenu.BackColor = renderer.ColorTable.ToolStripDropDownBackground;
        _contextMenu.ForeColor = FluentTrayColorTable.ToDrawingColor(palette.TextPrimary);
    }

    public void ShowNotice(string message, string? link = null)
    {
        _noticeLink = link;
        _notifyIcon.ShowBalloonTip(NoticeMilliseconds, "Xiaohei Desktop Pet", message, WinForms.ToolTipIcon.Warning);
    }

    private void OpenNoticeLink()
    {
        if (_noticeLink == null)
        {
            return;
        }

        try
        {
            new SystemProcessStarter().Start(new ProcessStartInfo { FileName = _noticeLink, UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            // No browser is registered; the link stays readable in the notice.
        }
    }

    public void ShowShield(string? reason)
    {
        _shieldReason = reason;
        ShowTooltip();
    }

    public void ShowSafeMode(bool isOn)
    {
        _isSafeMode = isOn;
        _notifyIcon.Icon = isOn ? _safeModeIcon : _petIcon;
        ShowTooltip();
    }

    private void ShowTooltip()
    {
        if (_isSafeMode)
        {
            _notifyIcon.Text = SafeModeTooltip;
            return;
        }

        _notifyIcon.Text = _shieldReason == null ? Tooltip : $"Xiaohei Desktop Pet - {_shieldReason}";
    }

    private WinForms.ContextMenuStrip BuildContextMenu()
    {
        // Without its own column a tick is hidden behind the item's icon.
        var menu = new WinForms.ContextMenuStrip
        {
            ShowCheckMargin = true,
            Padding = MenuPadding
        };

        _visibilityItem = new WinForms.ToolStripMenuItem(HidePetLabel, null, (_, _) => _toggleVisibility())
        {
            Tag = IconEye
        };
        _boldFont = new Font(_visibilityItem.Font, System.Drawing.FontStyle.Bold);
        _visibilityItem.Font = _boldFont;
        menu.Items.Add(_visibilityItem);
        _petItems.Add(_visibilityItem);

        WinForms.ToolStripItem recallItem =
            menu.Items.Add("Gọi tất cả về", null, (_, _) => RunUi(() => _world.RecallAll()));
        recallItem.Tag = IconRecall;
        _petItems.Add(recallItem);

        WinForms.ToolStripItem bubbleMenuItem =
            menu.Items.Add("Mở menu bong bóng", null, (_, _) => RunUi(_openBubbleMenu));
        bubbleMenuItem.Tag = IconCard;
        _petItems.Add(bubbleMenuItem);

        var tricksItem = new WinForms.ToolStripMenuItem("Biến trò / Đội hình") { Tag = IconSpark };
        AddFormationItems(tricksItem);
        menu.Items.Add(tricksItem);
        _petItems.Add(tricksItem);

        _skinsMenuItem = new WinForms.ToolStripMenuItem(SettingLabels.Skin) { Tag = IconPalette };
        RebuildSkinsSubMenu();
        menu.Items.Add(_skinsMenuItem);

        var stageModeItem = new WinForms.ToolStripMenuItem(SettingLabels.StageModeTitle) { Tag = IconMonitor };
        stageModeItem.DropDownItems.Add(StageModeItem(SettingLabels.DesktopOnly, StageMode.DesktopOnly));
        stageModeItem.DropDownItems.Add(StageModeItem(SettingLabels.DeskOnly, StageMode.DeskOnly));
        stageModeItem.DropDownItems.Add(StageModeItem(SettingLabels.DualStage, StageMode.DualStage));
        stageModeItem.DropDownItems.Add(new WinForms.ToolStripSeparator());
        WinForms.ToolStripMenuItem lockDeskItem = SettingItem(
            SettingLabels.LockDesk, s => s.DeskLocked, s => s.WithDeskLockToggled());
        lockDeskItem.Tag = IconPin;
        _lockDeskItem = lockDeskItem;
        stageModeItem.DropDownItems.Add(lockDeskItem);
        ApplyItemPadding(stageModeItem.DropDownItems);
        menu.Items.Add(stageModeItem);

        _activityItem = new WinForms.ToolStripMenuItem(SettingLabels.ActivityMenu) { Tag = IconSpark };
        menu.Items.Add(_activityItem);

        menu.Items.Add(new WinForms.ToolStripSeparator());

        WinForms.ToolStripMenuItem shieldItem = SettingItem(
            SettingLabels.ManualShield,
            s => s.ManualShield,
            s => s with { ManualShield = !s.ManualShield });
        shieldItem.Tag = IconEye;
        menu.Items.Add(shieldItem);

        WinForms.ToolStripMenuItem safeModeItem = SettingItem(
            SettingLabels.SafeMode,
            s => s.AntiCheatSafeMode,
            s => s with { AntiCheatSafeMode = !s.AntiCheatSafeMode });
        safeModeItem.Tag = IconWarning;
        safeModeItem.ToolTipText = SettingLabels.SafeModeCaveat;
        menu.Items.Add(safeModeItem);

        WinForms.ToolStripMenuItem muteItem = SettingItem(
            SettingLabels.MuteTypingAndEffects.Replace("&", "&&"),
            s => s.TypingAndEffectsMuted,
            s => s.WithTypingAndEffectsMuted(!s.TypingAndEffectsMuted));
        muteItem.Tag = IconSpeakerMuted;
        menu.Items.Add(muteItem);

        menu.Items.Add(new WinForms.ToolStripSeparator());

        if (_openPetStudio != null)
        {
            menu.Items.Add("Mở XiaoheiPetStudio", null, (_, _) => RunUi(_openPetStudio)).Tag = IconPalette;
        }

        menu.Items.Add(SettingLabels.Settings, null, (_, _) => _openSettings()).Tag = IconSettings;

        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Thoát", null, (_, _) => _exitApp()).Tag = IconClose;

        ApplyItemPadding(menu.Items);
        SyncMenuChecks();
        return menu;
    }

    private void AddFormationItems(WinForms.ToolStripMenuItem tricksItem)
    {
        void AddTrick(string icon, string text, Action trick)
        {
            WinForms.ToolStripItem item = tricksItem.DropDownItems.Add(text, null, (_, _) => RunUi(trick));
            item.Tag = icon;
            item.Padding = MenuItemPadding;
        }

        AddTrick(IconTower, "Xếp tháp trên đầu", () => _world.SetFormation(FormationMode.TowerStack));
        AddTrick(IconBowling, "Chơi Bowling", () => _world.SetFormation(FormationMode.BowlingGame));
        AddTrick(IconParade, "Xếp hàng diễu hành", () => _world.SetFormation(FormationMode.ParadeLine));
        AddTrick(IconOrbit, "Vòng tròn quỹ đạo", () => _world.SetFormation(FormationMode.OrbitRing));
        AddTrick(IconEye, "Ló đầu trốn tìm", () => _world.SetFormation(FormationMode.PeekSquad));
        AddTrick(IconSpark, "Hợp thể khổng lồ", () => _world.SetFormation(FormationMode.MegaMerged));
        AddTrick(IconLeaf, "Thả tự do", () => _world.SetFormation(FormationMode.FreeRoam));
        AddTrick(IconMoon, "Ngủ trưa", () => _world.TriggerNapTime());
    }

    private void SyncMenuChecks()
    {
        PetSettings settings = _settings.Current;
        foreach ((WinForms.ToolStripMenuItem item, Func<PetSettings, bool> isChosen) in _settingItems)
        {
            item.Checked = isChosen(settings);
        }

        foreach (WinForms.ToolStripItem item in _petItems)
        {
            item.Enabled = !settings.AntiCheatSafeMode && settings.HasDesktopStage;
        }

        if (_lockDeskItem != null)
        {
            _lockDeskItem.Enabled = !settings.AntiCheatSafeMode && settings.HasDeskStage;
        }

        if (_visibilityItem != null)
        {
            bool isVisible = !settings.AntiCheatSafeMode && (_isPetVisible?.Invoke() ?? true);
            _visibilityItem.Text = isVisible ? HidePetLabel : ShowPetLabel;
        }

        RebuildSkinsSubMenu();
        if (_activityItem != null)
        {
            _activityItem.Enabled = !settings.AntiCheatSafeMode;
            DeskMenu.FillActivities(_activityItem, _arbiter, RunUi);
            ApplyItemPadding(_activityItem.DropDownItems);
        }
    }

    private void RebuildSkinsSubMenu()
    {
        if (_skinsMenuItem == null)
        {
            return;
        }

        _world.SkinRegistry.Refresh();
        _skinsMenuItem.DropDownItems.Clear();

        IReadOnlyList<PetSkin> skins = _world.SkinRegistry.Skins;
        for (int i = 0; i < skins.Count; i++)
        {
            PetSkin skin = skins[i];
            void Select() => _settings.Update(s => s with { SkinId = skin.Id });
            var item = new WinForms.ToolStripMenuItem(skin.Name, null, (_, _) => RunUi(Select))
            {
                Checked = i == _world.CurrentSkinIndex,
                Padding = MenuItemPadding
            };
            _skinsMenuItem.DropDownItems.Add(item);
        }
    }

    private WinForms.ToolStripMenuItem StageModeItem(string text, StageMode mode)
        => SettingItem(text, s => s.StageMode == mode, s => s with { StageMode = mode });

    private WinForms.ToolStripMenuItem SettingItem(
        string text, Func<PetSettings, bool> isChosen, Func<PetSettings, PetSettings> change)
    {
        var item = new WinForms.ToolStripMenuItem(text, null, (_, _) => RunUi(() => _settings.Update(change)));
        _settingItems.Add((item, isChosen));
        return item;
    }

    private static void ApplyItemPadding(WinForms.ToolStripItemCollection items)
    {
        foreach (WinForms.ToolStripMenuItem item in items.OfType<WinForms.ToolStripMenuItem>())
        {
            item.Padding = MenuItemPadding;
        }
    }

    private static void RunUi(Action action)
    {
        if (Application.Current?.Dispatcher is { } dispatcher)
        {
            dispatcher.BeginInvoke(action);
            return;
        }

        action();
    }

    // Made once each: FromHandle does not own the handle, so one per switch would leak it.
    private static Icon CreateIcon(bool isSafeMode)
    {
        using Bitmap picture = TrayCatIcon.Draw(isSafeMode);
        return Icon.FromHandle(picture.GetHicon());
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        TrayMenuIcons.Release(_contextMenu);
        _contextMenu.Dispose();
        _boldFont?.Dispose();
        _disposed = true;
    }
}
