using System.Drawing;
using System.Drawing.Drawing2D;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using static XiaoheiDesktopPet.UI.VectorIcons;
using WinForms = System.Windows.Forms;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Windows System Tray icon and context menu for quick control of taskbar stance,
/// bubble menu, skins, sound, keyboard reactions, formations, pet count, and exiting cleanly.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly WinForms.ContextMenuStrip _contextMenu;
    private readonly PetWorld _world;
    private readonly IKeyboardInput _keyboard;
    private readonly Action _openBubbleMenu;
    private readonly Func<BubbleMenuStyle> _getMenuStyle;
    private readonly Action<BubbleMenuStyle> _setMenuStyle;
    private readonly Func<bool> _getSpanAllScreens;
    private readonly Action<bool> _setSpanAllScreens;
    private readonly Action<bool> _setWalkInsideTaskbar;
    private readonly Action _toggleVisibility;
    private readonly Action _exitApp;
    private readonly Action? _openPetStudio;
    private WinForms.ToolStripMenuItem? _nekoCardMenuItem;
    private WinForms.ToolStripMenuItem? _radialWheelMenuItem;
    private WinForms.ToolStripMenuItem? _allScreensMenuItem;
    private WinForms.ToolStripMenuItem? _primaryScreenMenuItem;
    private WinForms.ToolStripMenuItem? _skinsMenuItem;
    private bool _disposed;

    public bool IsMenuOpen => _contextMenu.Visible;

    public TrayIconService(
        PetWorld world,
        IKeyboardInput keyboard,
        Action openBubbleMenu,
        Func<BubbleMenuStyle> getMenuStyle,
        Action<BubbleMenuStyle> setMenuStyle,
        Func<bool> getSpanAllScreens,
        Action<bool> setSpanAllScreens,
        Action<bool> setWalkInsideTaskbar,
        Action toggleVisibility,
        Action exitApp,
        Action? openPetStudio = null)
    {
        _world = world;
        _keyboard = keyboard;
        _openBubbleMenu = openBubbleMenu;
        _getMenuStyle = getMenuStyle;
        _setMenuStyle = setMenuStyle;
        _getSpanAllScreens = getSpanAllScreens;
        _setSpanAllScreens = setSpanAllScreens;
        _setWalkInsideTaskbar = setWalkInsideTaskbar;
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
            Text = "Xiaohei Desktop Pet (Chuột phải mèo để mở menu)",
            Visible = true,
            ContextMenuStrip = _contextMenu
        };

        _notifyIcon.DoubleClick += (_, _) => _toggleVisibility();
    }

    private WinForms.ContextMenuStrip BuildContextMenu()
    {
        // Without its own column a tick is hidden behind the item's icon.
        var menu = new WinForms.ContextMenuStrip { ShowCheckMargin = true };

        menu.Items.Add("Mở menu bong bóng", null, (_, _) => RunUi(_openBubbleMenu)).Tag = IconCard;

        // Bubble menu layout style switcher
        var menuStyleItem = new WinForms.ToolStripMenuItem("Kiểu menu bong bóng") { Tag = IconWheel };
        _nekoCardMenuItem = new WinForms.ToolStripMenuItem("Thẻ kính mờ (Neko Glass Card)", null, (_, _) => RunUi(() => _setMenuStyle(BubbleMenuStyle.NekoGlassCard)));
        _radialWheelMenuItem = new WinForms.ToolStripMenuItem("Vòng tròn game (Radial Cat Wheel)", null, (_, _) => RunUi(() => _setMenuStyle(BubbleMenuStyle.RadialCatWheel)));
        menuStyleItem.DropDownItems.Add(_nekoCardMenuItem);
        menuStyleItem.DropDownItems.Add(_radialWheelMenuItem);
        menu.Items.Add(menuStyleItem);

        // Multi-monitor span mode
        var monitorItem = new WinForms.ToolStripMenuItem("Màn hình hiển thị") { Tag = IconMonitor };
        _allScreensMenuItem = new WinForms.ToolStripMenuItem("Tất cả màn hình (Chạy xuyên màn)", null, (_, _) => RunUi(() => _setSpanAllScreens(true)));
        _primaryScreenMenuItem = new WinForms.ToolStripMenuItem("Chỉ màn hình chính", null, (_, _) => RunUi(() => _setSpanAllScreens(false)));
        monitorItem.DropDownItems.Add(_allScreensMenuItem);
        monitorItem.DropDownItems.Add(_primaryScreenMenuItem);
        menu.Items.Add(monitorItem);

        SyncMenuChecks();

        menu.Items.Add(new WinForms.ToolStripSeparator());

        // Taskbar placement mode
        var taskbarModeItem = new WinForms.ToolStripMenuItem("Vị trí trên thanh Taskbar") { Tag = IconPin };
        taskbarModeItem.DropDownItems.Add("Ngồi ngay trên thanh Taskbar (Taskbar Pet)", null, (_, _) => RunUi(() => _setWalkInsideTaskbar(true)));
        taskbarModeItem.DropDownItems.Add("Đứng mép trên thanh Taskbar", null, (_, _) => RunUi(() => _setWalkInsideTaskbar(false)));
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
        _skinsMenuItem = new WinForms.ToolStripMenuItem("Đổi Skin / Màu lông") { Tag = IconPalette };
        RebuildSkinsSubMenu();
        menu.Items.Add(_skinsMenuItem);

        // Pet Count (3 - 12)
        var countItem = new WinForms.ToolStripMenuItem("Số lượng bé nhỏ (3–12)") { Tag = IconPaw };
        for (int c = 3; c <= 12; c++)
        {
            int count = c;
            countItem.DropDownItems.Add($"{count} bé", null, (_, _) => RunUi(() => _world.SetMiniBlobCount(count)));
        }
        menu.Items.Add(countItem);

        // Sound Theme
        var soundItem = new WinForms.ToolStripMenuItem("Âm thanh gõ phím && hiệu ứng") { Tag = IconSpeaker };
        soundItem.DropDownItems.Add("Soft Pop (Êm tai)", null, (_, _) => { _world.Sound.Enabled = true; _world.Sound.Theme = SoundTheme.SoftPop; });
        soundItem.DropDownItems.Add("Marimba (Nhẹ nhàng)", null, (_, _) => { _world.Sound.Enabled = true; _world.Sound.Theme = SoundTheme.Marimba; });
        soundItem.DropDownItems.Add("Cat Chirp (Meow nhẹ)", null, (_, _) => { _world.Sound.Enabled = true; _world.Sound.Theme = SoundTheme.CatChirp; });
        soundItem.DropDownItems.Add("Tắt tiếng (Mute)", null, (_, _) => { _world.Sound.Enabled = false; _world.Sound.Theme = SoundTheme.Muted; });
        menu.Items.Add(soundItem);

        // Keyboard reaction toggle
        var kbToggle = new WinForms.ToolStripMenuItem("Phản ứng khi gõ phím")
        {
            Tag = IconKeyboard,
            Checked = true,
            CheckOnClick = true
        };
        kbToggle.CheckedChanged += (_, _) => _keyboard.IsEnabled = kbToggle.Checked;
        menu.Items.Add(kbToggle);

        menu.Items.Add(new WinForms.ToolStripSeparator());
        if (_openPetStudio != null)
        {
            menu.Items.Add("Mở XiaoheiPetStudio", null, (_, _) => RunUi(_openPetStudio)).Tag = IconPalette;
        }

        menu.Items.Add("Gọi tất cả về", null, (_, _) => RunUi(() => _world.RecallAll())).Tag = IconRecall;
        menu.Items.Add("Ẩn / Hiện thú cưng", null, (_, _) => _toggleVisibility()).Tag = IconEye;
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Thoát", null, (_, _) => _exitApp()).Tag = IconClose;

        return menu;
    }

    private void SyncMenuChecks()
    {
        var current = _getMenuStyle();
        if (_nekoCardMenuItem != null)
            _nekoCardMenuItem.Checked = current == BubbleMenuStyle.NekoGlassCard;
        if (_radialWheelMenuItem != null)
            _radialWheelMenuItem.Checked = current == BubbleMenuStyle.RadialCatWheel;

        bool spanAll = _getSpanAllScreens();
        if (_allScreensMenuItem != null)
            _allScreensMenuItem.Checked = spanAll;
        if (_primaryScreenMenuItem != null)
        {
            _primaryScreenMenuItem.Checked = !spanAll;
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
            int idx = i;
            PetSkin skin = skins[i];
            var item = new WinForms.ToolStripMenuItem(skin.Name, null, (_, _) => RunUi(() => _world.SelectSkin(idx)))
            {
                Checked = idx == _world.CurrentSkinIndex
            };
            _skinsMenuItem.DropDownItems.Add(item);
        }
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
