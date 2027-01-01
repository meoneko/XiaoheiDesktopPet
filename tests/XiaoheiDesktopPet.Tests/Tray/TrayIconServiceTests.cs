using System;
using System.Linq;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.Theme;
using XiaoheiDesktopPet.Tray;
using Xunit;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;
using WpfColor = System.Windows.Media.Color;

namespace XiaoheiDesktopPet.Tests;

public sealed class TrayIconServiceTests
{
    [Fact]
    public void Compact_menu_has_thirteen_items_with_studio_and_twelve_without()
    {
        using var dir = new TemporaryDirectory();
        var settings = new SettingsStore(dir.Path, new ManualDebounceScheduler());
        var world = TestSkins.World(settings.Current.MiniCount);

        using var withStudio = new TrayIconService(
            world,
            settings,
            () => { },
            () => { },
            () => { },
            () => { },
            openPetStudio: () => { },
            isPetVisible: () => true);

        string[] withStudioTexts = TopLevelMenuTexts(withStudio.ContextMenu);
        Assert.Equal(13, withStudioTexts.Length);
        Assert.Contains("Mở XiaoheiPetStudio", withStudioTexts);

        using var withoutStudio = new TrayIconService(
            world,
            settings,
            () => { },
            () => { },
            () => { },
            () => { },
            openPetStudio: null,
            isPetVisible: () => true);

        string[] withoutStudioTexts = TopLevelMenuTexts(withoutStudio.ContextMenu);
        Assert.Equal(12, withoutStudioTexts.Length);
        Assert.DoesNotContain("Mở XiaoheiPetStudio", withoutStudioTexts);
    }

    [Fact]
    public void Compact_menu_omits_redundant_items_moved_to_settings_or_bubble_menu()
    {
        using var dir = new TemporaryDirectory();
        var settings = new SettingsStore(dir.Path, new ManualDebounceScheduler());
        var world = TestSkins.World(settings.Current.MiniCount);

        using var tray = new TrayIconService(
            world,
            settings,
            () => { },
            () => { },
            () => { },
            () => { });

        string[] texts = TopLevelMenuTexts(tray.ContextMenu);

        Assert.DoesNotContain(SettingLabels.MenuStyle, texts);
        Assert.DoesNotContain(SettingLabels.ScreenSpan, texts);
        Assert.DoesNotContain(SettingLabels.TaskbarPosition, texts);
        Assert.DoesNotContain(SettingLabels.MiniCount, texts);
        Assert.DoesNotContain(SettingLabels.TraySound.Replace("&", "&&"), texts);
        Assert.DoesNotContain(SettingLabels.KeyboardReaction, texts);
    }

    [Fact]
    public void Activities_open_from_the_tray_with_the_stage_off_and_close_while_it_is_locked()
    {
        using var dir = new TemporaryDirectory();
        var settings = new SettingsStore(dir.Path, new ManualDebounceScheduler());
        var arbiter = new ActivityArbiter(settings);
        var world = TestSkins.World(settings.Current.MiniCount);
        using var tray = new TrayIconService(
            world, settings, () => { }, () => { }, () => { }, () => { }, arbiter: arbiter);
        WinForms.ToolStripMenuItem menu = tray.ContextMenu.Items.OfType<WinForms.ToolStripMenuItem>()
            .Single(item => item.Text == SettingLabels.ActivityMenu);
        Assert.Equal(
            new[] { SettingLabels.Fishing, SettingLabels.Cafe, SettingLabels.Wand, SettingLabels.Piano },
            menu.DropDownItems.Cast<WinForms.ToolStripItem>().Select(i => i.Text));

        menu.DropDownItems[0].PerformClick();
        settings.Update(s => s.WithDeskLockToggled());
        tray.RefreshMenuState();

        Assert.Equal(StageMode.DualStage, settings.Current.StageMode);
        Assert.Equal(SettingLabels.CloseActivity, menu.DropDownItems[4].Text);
        menu.DropDownItems[4].PerformClick();
        Assert.Null(arbiter.Chosen);
    }

    [Fact]
    public void Visibility_item_is_bold_and_tracks_pet_visibility_and_safe_mode()
    {
        using var dir = new TemporaryDirectory();
        var settings = new SettingsStore(dir.Path, new ManualDebounceScheduler());
        var world = TestSkins.World(settings.Current.MiniCount);
        bool isVisible = true;

        using var tray = new TrayIconService(
            world,
            settings,
            () => { },
            () => { },
            () => { },
            () => { },
            isPetVisible: () => isVisible);

        WinForms.ToolStripMenuItem visibilityItem = tray.ContextMenu.Items
            .OfType<WinForms.ToolStripMenuItem>()
            .First();

        Assert.True(visibilityItem.Font.Bold);
        Assert.Equal("Ẩn thú cưng", visibilityItem.Text);
        Assert.True(visibilityItem.Enabled);

        isVisible = false;
        tray.RefreshMenuState();
        Assert.Equal("Hiện thú cưng", visibilityItem.Text);
        Assert.True(visibilityItem.Enabled);

        isVisible = true;
        settings.Update(s => s with { AntiCheatSafeMode = true });
        tray.RefreshMenuState();
        Assert.Equal("Hiện thú cưng", visibilityItem.Text);
        Assert.False(visibilityItem.Enabled);
    }

    [Fact]
    public void Anti_cheat_safe_mode_disables_all_pet_items_and_sets_caveat_tooltip()
    {
        using var dir = new TemporaryDirectory();
        var settings = new SettingsStore(dir.Path, new ManualDebounceScheduler());
        var world = TestSkins.World(settings.Current.MiniCount);

        using var tray = new TrayIconService(
            world,
            settings,
            () => { },
            () => { },
            () => { },
            () => { },
            isPetVisible: () => true);

        settings.Update(s => s with { AntiCheatSafeMode = true });
        tray.RefreshMenuState();

        WinForms.ToolStripMenuItem[] items = tray.ContextMenu.Items
            .OfType<WinForms.ToolStripMenuItem>()
            .ToArray();

        Assert.False(FindItem(items, "Hiện thú cưng").Enabled);
        Assert.False(FindItem(items, "Gọi tất cả về").Enabled);
        Assert.False(FindItem(items, "Mở menu bong bóng").Enabled);
        Assert.False(FindItem(items, "Biến trò / Đội hình").Enabled);
        Assert.True(FindItem(items, SettingLabels.Skin).Enabled);
        Assert.True(FindItem(items, SettingLabels.ManualShield).Enabled);

        WinForms.ToolStripMenuItem safeModeItem = FindItem(items, SettingLabels.SafeMode);
        Assert.True(safeModeItem.Enabled);
        Assert.True(safeModeItem.Checked);
        Assert.Equal(SettingLabels.SafeModeCaveat, safeModeItem.ToolTipText);
    }

    [Fact]
    public void Mute_item_toggles_typing_and_effects_muted_in_one_click()
    {
        using var dir = new TemporaryDirectory();
        var settings = new SettingsStore(dir.Path, new ManualDebounceScheduler());
        var world = TestSkins.World(settings.Current.MiniCount);

        using var tray = new TrayIconService(
            world,
            settings,
            () => { },
            () => { },
            () => { },
            () => { });

        WinForms.ToolStripMenuItem muteItem = FindItem(
            tray.ContextMenu.Items.OfType<WinForms.ToolStripMenuItem>(),
            SettingLabels.MuteTypingAndEffects.Replace("&", "&&"));

        Assert.False(settings.Current.TypingAndEffectsMuted);
        Assert.False(muteItem.Checked);

        muteItem.PerformClick();
        tray.RefreshMenuState();
        Assert.True(settings.Current.TypingAndEffectsMuted);
        Assert.True(muteItem.Checked);

        muteItem.PerformClick();
        tray.RefreshMenuState();
        Assert.False(settings.Current.TypingAndEffectsMuted);
        Assert.False(muteItem.Checked);
    }

    [Fact]
    public void Fluent_tray_renderer_uses_palette_colors_for_light_dark_and_high_contrast()
    {
        FluentThemePalette light = FluentThemePalette.Resolve(true, false, WpfColor.FromRgb(0x00, 0x67, 0xC0), false);
        FluentThemePalette dark = FluentThemePalette.Resolve(false, false, WpfColor.FromRgb(0x60, 0xCD, 0xFF), false);
        FluentThemePalette highContrast = FluentThemePalette.Resolve(true, true, null, true);

        var lightRenderer = new FluentTrayRenderer(light);
        var darkRenderer = new FluentTrayRenderer(dark);
        var highContrastRenderer = new FluentTrayRenderer(highContrast);

        Assert.Equal(Drawing.Color.FromArgb(0xFF, 0xFF, 0xFF), lightRenderer.ColorTable.ToolStripDropDownBackground);
        Assert.Equal(Drawing.Color.FromArgb(0xFF, 0xFF, 0xFF), lightRenderer.ColorTable.ImageMarginGradientMiddle);
        Assert.Equal(Drawing.Color.FromArgb(0x2B, 0x2B, 0x2B), darkRenderer.ColorTable.ToolStripDropDownBackground);
        Assert.Equal(Drawing.Color.FromArgb(0x2B, 0x2B, 0x2B), darkRenderer.ColorTable.ImageMarginGradientMiddle);
        Assert.Equal(
            Drawing.Color.FromArgb(
                highContrast.CardBackground.A,
                highContrast.CardBackground.R,
                highContrast.CardBackground.G,
                highContrast.CardBackground.B),
            highContrastRenderer.ColorTable.ToolStripDropDownBackground);
        Assert.Equal(
            Drawing.Color.FromArgb(
                highContrast.Accent.A,
                highContrast.Accent.R,
                highContrast.Accent.G,
                highContrast.Accent.B),
            highContrastRenderer.ColorTable.MenuItemSelected);
    }

    [Fact]
    public void Tray_icon_service_assigns_fluent_renderer_and_updates_icon_ink_for_dark_surface()
    {
        using var dir = new TemporaryDirectory();
        var settings = new SettingsStore(dir.Path, new ManualDebounceScheduler());
        var world = TestSkins.World(settings.Current.MiniCount);

        using var tray = new TrayIconService(
            world,
            settings,
            () => { },
            () => { },
            () => { },
            () => { });

        Assert.IsType<FluentTrayRenderer>(tray.ContextMenu.Renderer);

        FluentThemePalette dark = FluentThemePalette.Resolve(false, false, null, false);
        tray.ContextMenu.Renderer = new FluentTrayRenderer(dark);
        TrayMenuIcons.Apply(tray.ContextMenu);

        WinForms.ToolStripMenuItem exitItem = FindItem(
            tray.ContextMenu.Items.OfType<WinForms.ToolStripMenuItem>(),
            "Thoát");
        Assert.NotNull(exitItem.Image);
        Drawing.Bitmap bitmap = Assert.IsType<Drawing.Bitmap>(exitItem.Image);
        Drawing.Color expectedInk = TrayMenuIcons.InkFor(Drawing.Color.FromArgb(0x2B, 0x2B, 0x2B));
        bool hasExpectedInk = Enumerable
            .Range(0, bitmap.Width * bitmap.Height)
            .Select(i => bitmap.GetPixel(i % bitmap.Width, i / bitmap.Width))
            .Any(pixel => pixel.A >= 180 && Math.Abs(pixel.R - expectedInk.R) <= 4);
        Assert.True(hasExpectedInk);
    }

    private static WinForms.ToolStripMenuItem FindItem(
        System.Collections.Generic.IEnumerable<WinForms.ToolStripMenuItem> items,
        string text)
    {
        return items.Single(item => item.Text == text);
    }

    private static string[] TopLevelMenuTexts(WinForms.ContextMenuStrip menu)
    {
        return menu.Items
            .OfType<WinForms.ToolStripMenuItem>()
            .Select(item => item.Text ?? string.Empty)
            .ToArray();
    }
}
