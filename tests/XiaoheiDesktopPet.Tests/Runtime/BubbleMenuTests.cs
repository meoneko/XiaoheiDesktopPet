using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using XiaoheiDesktopPet.Runtime;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class BubbleMenuTests : IDisposable
{
    private const BubbleMenuStyle Card = BubbleMenuStyle.NekoGlassCard;
    private const BubbleMenuStyle Wheel = BubbleMenuStyle.RadialCatWheel;
    private const double StageWidth = 1600;
    private const double StageHeight = 900;

    private readonly TemporaryDirectory _dataRoot = new();

    public void Dispose() => _dataRoot.Dispose();

    // The last name is the button under test; the ones before it open the way to it.
    [Theory]
    [InlineData(Card, "Súng cao su", "closed, armed")]
    [InlineData(Card, "Gọi cả đàn về", "closed, FreeRoam, cat Recalling")]
    [InlineData(Card, "Bowling", "closed, BowlingGame, armed")]
    [InlineData(Card, "Hợp thể", "closed, MegaMerged")]
    [InlineData(Card, "Ló đầu", "closed, PeekSquad")]
    [InlineData(Card, "Ngủ", "closed, FreeRoam, cat Sleeping")]
    [InlineData(Card, "Đội hình > Diễu hành", "closed, ParadeLine, cat Walking")]
    [InlineData(Card, "Đội hình > Quỹ đạo", "closed, OrbitRing")]
    [InlineData(Card, "Đội hình > Tự do", "closed, FreeRoam")]
    [InlineData(Card, "Đội hình > −", "5 minis")]
    [InlineData(Card, "Đội hình > +", "7 minis")]
    [InlineData(Card, "Đội hình > Biến trò > Tháp", "closed")]
    [InlineData(Card, "Mochi Trắng", "skin mochi")]
    [InlineData(Card, "Vòng", "RadialCatWheel")]
    [InlineData(Card, "Taskbar", "above taskbar")]
    [InlineData(Card, "Cài đặt", "closed, settings asked for")]
    [InlineData(Card, "Đóng menu (Esc)", "closed")]
    [InlineData(Wheel, "Súng cao su", "closed, armed")]
    [InlineData(Wheel, "Gọi về", "closed, FreeRoam, cat Recalling")]
    [InlineData(Wheel, "Biến trò > Xếp tháp", "closed")]
    [InlineData(Wheel, "Biến trò > Bowling", "closed, BowlingGame, armed")]
    [InlineData(Wheel, "Biến trò > Hợp thể", "closed, MegaMerged")]
    [InlineData(Wheel, "Biến trò > Ló đầu", "closed, PeekSquad")]
    [InlineData(Wheel, "Biến trò > Ngủ trưa", "closed, FreeRoam, cat Sleeping")]
    [InlineData(Wheel, "Đội (6) > Diễu hành", "closed, ParadeLine, cat Walking")]
    [InlineData(Wheel, "Đội (6) > Quỹ đạo", "closed, OrbitRing")]
    [InlineData(Wheel, "Đội (6) > Tự do", "closed, FreeRoam")]
    [InlineData(Wheel, "Đội (6) > −", "5 minis")]
    [InlineData(Wheel, "Đội (6) > +", "7 minis")]
    [InlineData(Wheel, "Đội (6) > Mép trên", "above taskbar")]
    [InlineData(Wheel, "Skin > Mochi Trắng", "skin mochi")]
    [InlineData(Wheel, "Thẻ kính", "NekoGlassCard")]
    [InlineData(Wheel, "Cài đặt", "closed, settings asked for")]
    [InlineData(Wheel, "Đóng menu (Esc)", "closed")]
    public void Each_button_does_what_it_says(BubbleMenuStyle style, string path, string change)
    {
        WithMenu(style, (menu, describe) =>
        {
            string[] names = path.Split(" > ");
            foreach (string name in names[..^1])
            {
                Click(menu, name);
            }

            string[] before = describe();
            Click(menu, names[^1]);

            Assert.Equal(change, string.Join(", ", describe().Except(before)));
        });
    }

    [Theory]
    [InlineData("Biến trò", "Xếp tháp")]
    [InlineData("Đội (6)", "Diễu hành")]
    [InlineData("Skin", "Mochi Trắng")]
    public void An_orb_opens_its_bar_and_closes_it_again(string orb, string inBar)
    {
        WithMenu(Wheel, (menu, _) =>
        {
            Assert.Empty(Buttons(menu, inBar));

            Click(menu, orb);
            Assert.Single(Buttons(menu, inBar));

            Click(menu, orb);
            Assert.Empty(Buttons(menu, inBar));
        });
    }

    [Theory]
    [InlineData(Card, 0, 0)]
    [InlineData(Card, StageWidth, StageHeight)]
    [InlineData(Wheel, 0, 0)]
    [InlineData(Wheel, StageWidth, StageHeight)]
    public void The_menu_stays_on_the_stage_next_to_a_pet_in_a_corner(BubbleMenuStyle style, double petX, double petY)
    {
        WithMenu(style, (menu, _) =>
        {
            menu.ShowNear(new Point(petX, petY), StageWidth, StageHeight);

            var shell = (FrameworkElement)menu.Children[0];
            var bounds = new Rect(new Point(Canvas.GetLeft(shell), Canvas.GetTop(shell)), shell.DesiredSize);
            Assert.True(new Rect(0, 0, StageWidth, StageHeight).Contains(bounds), $"{bounds}");
            Assert.True(menu.IsPointInsideMenu(bounds.TopLeft));
            Assert.False(menu.IsPointInsideMenu(new Point(StageWidth / 2, StageHeight / 2)));
        });
    }

    private void WithMenu(BubbleMenuStyle style, Action<BubbleMenuPanel, Func<string[]>> assert)
    {
        StaThread.Run(() =>
        {
            using var settings = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
            settings.Update(s => s with { MenuStyle = style, WalkInsideTaskbar = true });
            PetWorld world = TestSkins.World();
            var menu = new BubbleMenuPanel(world, settings);
            bool areSettingsAskedFor = false;
            menu.SettingsRequested += () => areSettingsAskedFor = true;
            menu.ShowNear(new Point(800, 800), StageWidth, StageHeight);

            assert(menu, () => new[]
            {
                menu.IsMenuOpen ? "open" : "closed",
                $"{world.CurrentFormation}",
                world.SlingshotModeArmed ? "armed" : "not armed",
                $"cat {world.MainCat.State}",
                $"{settings.Current.MiniCount} minis",
                $"skin {settings.Current.SkinId}",
                $"{settings.Current.MenuStyle}",
                settings.Current.WalkInsideTaskbar ? "in taskbar" : "above taskbar",
                areSettingsAskedFor ? "settings asked for" : "settings not asked for"
            });
        });
    }

    private static void Click(BubbleMenuPanel menu, string name)
        => Assert.Single(Buttons(menu, name)).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
        {
            RoutedEvent = UIElement.MouseLeftButtonUpEvent
        });

    private static FrameworkElement[] Buttons(BubbleMenuPanel menu, string name) => Descendants(menu)
        .OfType<FrameworkElement>()
        .Where(element => element.Cursor != null)
        .Where(element => Equals(element.ToolTip, name)
            || Descendants(element).OfType<TextBlock>().Any(text => text.Text == name))
        .ToArray();

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        foreach (DependencyObject child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            yield return child;
            foreach (DependencyObject deeper in Descendants(child))
            {
                yield return deeper;
            }
        }
    }
}
