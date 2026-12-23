using System.Drawing;
using System.Drawing.Drawing2D;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using WinForms = System.Windows.Forms;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Windows System Tray icon and context menu for quick control of taskbar stance,
/// bubble menu, skins, sound, keyboard reactions, formations, pet count, and exiting cleanly.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly PetWorld _world;
    private readonly GlobalKeyboardHook _keyboardHook;
    private readonly Action _openBubbleMenu;
    private readonly Action<bool> _setWalkInsideTaskbar;
    private readonly Action _toggleVisibility;
    private readonly Action _exitApp;
    private bool _disposed;

    public TrayIconService(
        PetWorld world,
        GlobalKeyboardHook keyboardHook,
        Action openBubbleMenu,
        Action<bool> setWalkInsideTaskbar,
        Action toggleVisibility,
        Action exitApp)
    {
        _world = world;
        _keyboardHook = keyboardHook;
        _openBubbleMenu = openBubbleMenu;
        _setWalkInsideTaskbar = setWalkInsideTaskbar;
        _toggleVisibility = toggleVisibility;
        _exitApp = exitApp;

        _notifyIcon = new WinForms.NotifyIcon
        {
            Icon = CreateCuteCatTrayIcon(),
            Text = "Xiaohei Desktop Pet (Chuột phải mèo để mở menu)",
            Visible = true,
            ContextMenuStrip = BuildContextMenu()
        };

        _notifyIcon.DoubleClick += (_, _) => _toggleVisibility();
    }

    private WinForms.ContextMenuStrip BuildContextMenu()
    {
        var menu = new WinForms.ContextMenuStrip();

        menu.Items.Add("💬 Mở menu bong bóng", null, (_, _) => RunUi(_openBubbleMenu));
        menu.Items.Add(new WinForms.ToolStripSeparator());

        // Taskbar placement mode
        var taskbarModeItem = new WinForms.ToolStripMenuItem("📌 Vị trí trên thanh Taskbar");
        taskbarModeItem.DropDownItems.Add("Ngồi ngay trên thanh Taskbar (Taskbar Pet)", null, (_, _) => RunUi(() => _setWalkInsideTaskbar(true)));
        taskbarModeItem.DropDownItems.Add("Đứng mép trên thanh Taskbar", null, (_, _) => RunUi(() => _setWalkInsideTaskbar(false)));
        menu.Items.Add(taskbarModeItem);

        // Tricks & Formations
        var tricksItem = new WinForms.ToolStripMenuItem("✨ Biến trò / Đội hình");
        tricksItem.DropDownItems.Add("🗼 Xếp tháp trên đầu", null, (_, _) => RunUi(() => _world.SetFormation(FormationMode.TowerStack)));
        tricksItem.DropDownItems.Add("🎳 Chơi Bowling", null, (_, _) => RunUi(() => _world.SetFormation(FormationMode.BowlingGame)));
        tricksItem.DropDownItems.Add("🚶 Xếp hàng diễu hành", null, (_, _) => RunUi(() => _world.SetFormation(FormationMode.ParadeLine)));
        tricksItem.DropDownItems.Add("🪐 Vòng tròn quỹ đạo", null, (_, _) => RunUi(() => _world.SetFormation(FormationMode.OrbitRing)));
        tricksItem.DropDownItems.Add("👀 Ló đầu trốn tìm", null, (_, _) => RunUi(() => _world.SetFormation(FormationMode.PeekSquad)));
        tricksItem.DropDownItems.Add("💥 Hợp thể khổng lồ", null, (_, _) => RunUi(() => _world.SetFormation(FormationMode.MegaMerged)));
        tricksItem.DropDownItems.Add("🌿 Thả tự do", null, (_, _) => RunUi(() => _world.SetFormation(FormationMode.FreeRoam)));
        tricksItem.DropDownItems.Add("💤 Ngủ trưa", null, (_, _) => RunUi(() => _world.TriggerNapTime()));
        menu.Items.Add(tricksItem);

        // Skins
        var skinsItem = new WinForms.ToolStripMenuItem("🎨 Đổi Skin / Màu lông");
        for (int i = 0; i < PetSkin.BuiltInSkins.Count; i++)
        {
            int idx = i;
            var skin = PetSkin.BuiltInSkins[i];
            skinsItem.DropDownItems.Add(skin.Name, null, (_, _) => RunUi(() => _world.SelectSkin(idx)));
        }
        menu.Items.Add(skinsItem);

        // Pet Count (3 - 12)
        var countItem = new WinForms.ToolStripMenuItem("🐾 Số lượng bé nhỏ (3–12)");
        for (int c = 3; c <= 12; c++)
        {
            int count = c;
            countItem.DropDownItems.Add($"{count} bé", null, (_, _) => RunUi(() => _world.SetMiniBlobCount(count)));
        }
        menu.Items.Add(countItem);

        // Sound Theme
        var soundItem = new WinForms.ToolStripMenuItem("🔊 Âm thanh gõ phím & hiệu ứng");
        soundItem.DropDownItems.Add("Soft Pop (Êm tai)", null, (_, _) => { _world.Sound.Enabled = true; _world.Sound.Theme = SoundTheme.SoftPop; });
        soundItem.DropDownItems.Add("Marimba (Nhẹ nhàng)", null, (_, _) => { _world.Sound.Enabled = true; _world.Sound.Theme = SoundTheme.Marimba; });
        soundItem.DropDownItems.Add("Cat Chirp (Meow nhẹ)", null, (_, _) => { _world.Sound.Enabled = true; _world.Sound.Theme = SoundTheme.CatChirp; });
        soundItem.DropDownItems.Add("Tắt tiếng (Mute)", null, (_, _) => { _world.Sound.Enabled = false; _world.Sound.Theme = SoundTheme.Muted; });
        menu.Items.Add(soundItem);

        // Keyboard reaction toggle
        var kbToggle = new WinForms.ToolStripMenuItem("⌨️ Phản ứng khi gõ phím")
        {
            Checked = true,
            CheckOnClick = true
        };
        kbToggle.CheckedChanged += (_, _) => _keyboardHook.IsEnabled = kbToggle.Checked;
        menu.Items.Add(kbToggle);

        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("📣 Gọi tất cả về", null, (_, _) => RunUi(() => _world.RecallAll()));
        menu.Items.Add("👁️ Ẩn / Hiện thú cưng", null, (_, _) => _toggleVisibility());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("✕ Thoát", null, (_, _) => _exitApp());

        return menu;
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
        _disposed = true;
    }
}
