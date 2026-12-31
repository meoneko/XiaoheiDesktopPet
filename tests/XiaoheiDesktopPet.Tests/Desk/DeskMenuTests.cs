using System;
using System.Linq;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.Settings;
using Xunit;
using WinForms = System.Windows.Forms;

namespace XiaoheiDesktopPet.Tests;

public sealed class DeskMenuTests : IDisposable
{
    private static readonly PetSkin[] Skins =
    {
        new() { Id = "xiaohei", Name = "Tiểu Hắc" },
        new() { Id = "calico", Name = "Tam Thể" }
    };

    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SettingsStore _settings;
    private readonly DeskMenu _menu;
    private int _wardrobeOpenings;

    public DeskMenuTests()
    {
        _settings = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
        _menu = new DeskMenu(_settings, () => Skins, action => action(), () => _wardrobeOpenings++,
            new ActivityArbiter(_settings));
    }

    public void Dispose()
    {
        _settings.Dispose();
        _dataRoot.Dispose();
    }

    [Fact]
    public void The_menu_offers_lock_skin_wardrobe_activities_and_close_each_with_a_label_and_an_icon()
    {
        StaThread.Run(() =>
        {
            WinForms.ToolStripMenuItem[] items = Items(_menu.Build());

            Assert.Equal(
                new[]
                {
                    SettingLabels.LockDesk, SettingLabels.Skin, SettingLabels.OpenWardrobe, SettingLabels.ActivityMenu,
                    SettingLabels.CloseDesk
                },
                items.Select(item => item.Text));
            Assert.All(items, item => Assert.NotNull(item.Image));
            Assert.Equal(DeskShortcut.Keys, items[0].ShortcutKeyDisplayString);
        });
    }

    [Fact]
    public void Lock_skin_and_close_change_the_settings_both_stages_follow()
    {
        _settings.Update(settings => settings with { StageMode = StageMode.DeskOnly });

        StaThread.Run(() =>
        {
            Items(_menu.Build())[0].PerformClick();
            var skins = Items(_menu.Build())[1].DropDownItems.OfType<WinForms.ToolStripMenuItem>().ToArray();
            Assert.Equal(new[] { true, false }, skins.Select(item => item.Checked));
            skins[1].PerformClick();
            Items(_menu.Build())[2].PerformClick();
            Items(_menu.Build())[4].PerformClick();
        });

        Assert.Equal(1, _wardrobeOpenings);
        Assert.True(_settings.Current.DeskLocked);
        Assert.Equal("calico", _settings.Current.SkinId);
        Assert.Equal(StageMode.DesktopOnly, _settings.Current.StageMode);
    }

    private static WinForms.ToolStripMenuItem[] Items(WinForms.ContextMenuStrip menu)
        => menu.Items.OfType<WinForms.ToolStripMenuItem>().ToArray();
}
