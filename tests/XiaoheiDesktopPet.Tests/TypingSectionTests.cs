using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class TypingSectionTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly FakeTimeProvider _time = new();

    public void Dispose() => _dataRoot.Dispose();

    [Fact]
    public void Numbers_follow_the_typing_without_replacing_any_control()
    {
        WithSection((view, typing) =>
        {
            UIElement[] controls = view.Children.Cast<UIElement>().ToArray();

            for (int key = 0; key < 1234; key++)
            {
                typing.CountKey();
            }

            StaThread.Pump();

            Assert.Contains("Hôm nay: 1.234 lần", Texts(view));
            Assert.Contains("Tổng cộng: 1.234 lần", Texts(view));
            Assert.Equal(controls, view.Children.Cast<UIElement>());
        });
    }

    [Fact]
    public void An_open_section_rolls_over_to_the_new_day_without_a_key_press()
    {
        WithSection((view, typing) =>
        {
            typing.CountKey();

            _time.Advance(TimeSpan.FromDays(1));
            typing.Tick();
            StaThread.Pump();

            Assert.Contains("Hôm nay: 0 lần", Texts(view));
            Assert.Contains("Tổng cộng: 1 lần", Texts(view));
        });
    }

    [Fact]
    public void Reset_happens_only_after_it_is_confirmed()
    {
        WithSection((view, typing) =>
        {
            typing.CountKey();
            UIElement confirmation = Named<FrameworkElement>(view, "Xác nhận đặt lại");
            Assert.Equal(Visibility.Collapsed, confirmation.Visibility);

            Click(view, "Đặt lại số đếm");

            Assert.Equal(Visibility.Visible, confirmation.Visibility);
            Assert.Contains("Số hôm nay và tổng cộng đều về 0", string.Join(" ", Texts(view)));
            Assert.Equal(1, typing.Total);

            Click(view, "Không");

            Assert.Equal(Visibility.Collapsed, confirmation.Visibility);
            Assert.Equal(1, typing.Total);

            Click(view, "Đặt lại số đếm");
            Click(view, "Đặt lại về 0");
            StaThread.Pump();

            Assert.Equal(Visibility.Collapsed, confirmation.Visibility);
            Assert.Equal(0, typing.Today);
            Assert.Equal(0, typing.Total);
            Assert.Contains("Hôm nay: 0 lần", Texts(view));
        });
    }

    [Fact]
    public void The_section_says_what_is_stored_and_when_nothing_is_counted()
    {
        WithSection((view, _) =>
        {
            string text = string.Join(" ", Texts(view));

            Assert.Contains("Không lưu phím đã gõ, thời điểm gõ hay tên ứng dụng", text);
            Assert.Contains("Khi tắt \"Phản ứng khi gõ phím\"", text);
            Assert.DoesNotContain("phiên bản mới hơn", text);
        });
    }

    [Fact]
    public void A_progress_file_that_cannot_be_saved_shows_its_warning_and_reset_still_works()
    {
        File.WriteAllText(_dataRoot.File("progress.json"), """{ "schemaVersion": 99 }""");

        WithSection((view, typing) =>
        {
            typing.CountKey();

            Click(view, "Đặt lại số đếm");
            Click(view, "Đặt lại về 0");

            Assert.Equal(0, typing.Total);
            Assert.Contains("phiên bản mới hơn", string.Join(" ", Texts(view)));
        });
    }

    [Fact]
    public void A_closed_section_stops_listening()
    {
        using var store = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
        var typing = new TypingProgress(store, _time);
        var model = new TypingViewModel(typing, store.LoadOutcome);
        int announcements = 0;
        model.PropertyChanged += (_, _) => announcements++;
        typing.CountKey();
        Assert.True(announcements > 0);

        model.Dispose();
        announcements = 0;
        typing.CountKey();

        Assert.Equal(0, announcements);
    }

    [Fact]
    public void Today_and_total_counts_are_presented_in_separate_stat_tiles()
    {
        WithSection((view, typing) =>
        {
            typing.CountKey();
            StaThread.Pump();

            Border todayTile = Named<Border>(view, "Hôm nay");
            Border totalTile = Named<Border>(view, "Tổng cộng");

            Assert.Contains("Hôm nay: 1 lần", Texts(todayTile));
            Assert.Contains("Tổng cộng: 1 lần", Texts(totalTile));
        });
    }

    private void WithSection(Action<TypingSectionView, TypingProgress> assert)
    {
        StaThread.Run(() =>
        {
            using var store = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
            var typing = new TypingProgress(store, _time);
            using var model = new TypingViewModel(typing, store.LoadOutcome);
            var view = new TypingSectionView(model);
            StaThread.Pump();

            assert(view, typing);
        });
    }

    private static void Click(DependencyObject root, string name)
        => Named<Button>(root, name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static string[] Texts(DependencyObject root)
        => Descendants(root).OfType<TextBlock>().Select(block => block.Text).ToArray();

    private static T Named<T>(DependencyObject root, string name)
        where T : DependencyObject
        => Descendants(root).OfType<T>().Single(element => AutomationProperties.GetName(element) == name);

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        foreach (DependencyObject child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;
            foreach (DependencyObject descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }
}
