using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using XiaoheiDesktopPet.UI;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class CompanionNoteViewTests
{
    private static readonly string Longest =
        CompanionText.Note(
            string.Concat(Enumerable.Repeat("đã chạy xong bộ kiểm thử của dự án ", 9)), McpTools.MaxNoteLength);

    private readonly CompanionSessions _sessions = new();
    private readonly CompanionStack _stack = new();
    private readonly CompanionCues _cues = new();
    private readonly PetWorld _world = new();
    private double _now;

    public CompanionNoteViewTests()
    {
        _world.UpdateStageBounds(1920, 1080, 1040);
        Place(960, 1040);
    }

    [Theory]
    [InlineData(false, "Trợ lý AI nhắn")]
    [InlineData(true, "Trợ lý AI báo cột mốc")]
    public void The_card_says_an_agent_wrote_it(bool isMilestone, string header)
    {
        Show("Cần bạn duyệt quyền", isMilestone);

        StaThread.Run(() =>
        {
            string text = TextOf(Follow(Rect.Empty));

            Assert.Contains(header, text);
            Assert.Contains("Cần bạn duyệt quyền", text);
        });
    }

    [Theory]
    [InlineData(960, 1040)]
    [InlineData(960, 500)]
    [InlineData(960, 90)]
    [InlineData(0, 1040)]
    [InlineData(1920, 1040)]
    [InlineData(0, 90)]
    [InlineData(1920, 90)]
    [InlineData(200, 250)]
    [InlineData(1700, 250)]
    public void With_four_badges_it_stays_on_the_screen_and_covers_neither_them_nor_the_cat(double x, double y)
    {
        for (int index = 0; index < 4; index++)
        {
            _sessions.Apply(
                new CompanionEvent("claude-code", $"s{index}", CompanionState.WaitingApproval, "du-an-rat-dai-ten"),
                ++_now);
        }

        _stack.Update(_sessions.All);
        Place(x, y);
        Show(Longest);

        StaThread.Run(() =>
        {
            var stack = new CompanionStackView(_stack);
            stack.Follow(_world, 1.0);
            CompanionNoteView view = Follow(stack.ShownBounds);

            Rect card = view.ShownArea;
            Assert.False(card.IsEmpty);
            Assert.True(new Rect(0, 0, 1920, 1040).Contains(card), card.ToString());
            foreach (Rect badge in stack.ShownAreas())
            {
                Assert.False(Overlaps(card, badge), $"{card} over {badge}");
            }

            Assert.False(Overlaps(card, CompanionStackPlacement.CatArea(_world)), card.ToString());
        });
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    public void Nothing_is_drawn_outside_the_card(double dpi)
    {
        Show("a" + new string('\u0301', 100) + " " + Longest);

        StaThread.Run(() =>
        {
            CompanionNoteView view = Follow(Rect.Empty, dpi);

            Rect drawn = VisualTreeHelper.GetDescendantBounds(view);
            Rect card = view.ShownArea;
            card.Inflate(1, 1);
            Assert.True(card.Contains(drawn), $"{drawn} outside {card}");
        });
    }

    [Fact]
    public void It_takes_the_mouse_only_where_it_is_and_only_while_there_is_a_note()
    {
        Show("chào");

        StaThread.Run(() =>
        {
            CompanionNoteView view = Follow(Rect.Empty);
            Rect card = view.ShownArea;

            Assert.True(view.Covers(new Point(card.Left + 2, card.Top + 2)));
            Assert.False(view.Covers(new Point(card.Left - 2, card.Top + 2)));
            _cues.Drop();
            view.Follow(_world, 1.0, Rect.Empty);
            Assert.False(view.Covers(new Point(card.Left + 2, card.Top + 2)));
            Assert.Empty(TextOf(view));
        });
    }

    [Fact]
    public void Nothing_is_built_and_nothing_is_allocated_while_only_the_cat_moves()
    {
        Show("chào");

        StaThread.Run(() =>
        {
            var view = new CompanionNoteView(_cues);
            Walk(view, frames: 100);
            int built = view.BuildCount;

            long before = GC.GetAllocatedBytesForCurrentThread();
            Walk(view, frames: 1000);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.Equal(built, view.BuildCount);
            Assert.Equal(0, allocated);
        });
    }

    private void Place(double x, double y)
    {
        _world.MainCat.X = x;
        _world.MainCat.Y = y;
    }

    private void Show(string text, bool isMilestone = false)
        => Assert.Equal(
            CompanionCueOutcome.Shown,
            _cues.Show(new CompanionCue(null, new CompanionNote(text, isMilestone)), 0));

    private CompanionNoteView Follow(Rect badges, double dpi = 1.0)
    {
        var view = new CompanionNoteView(_cues);
        view.Follow(_world, dpi, badges);
        return view;
    }

    private void Walk(CompanionNoteView view, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            _world.MainCat.X = 800 + ((frame % 200) * 1.3);
            view.Follow(_world, 1.0, Rect.Empty);
        }
    }

    private static bool Overlaps(Rect card, Rect other)
    {
        Rect shared = Rect.Intersect(card, other);
        return !shared.IsEmpty && (shared.Width > 0.5) && (shared.Height > 0.5);
    }

    private static string TextOf(DependencyObject view)
    {
        IEnumerable<Drawing> drawings = Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(view))
            .Select(index => VisualTreeHelper.GetDrawing((Visual)VisualTreeHelper.GetChild(view, index)))
            .OfType<Drawing>()
            .SelectMany(Flatten);
        return string.Concat(drawings.OfType<GlyphRunDrawing>().SelectMany(run => run.GlyphRun.Characters));
    }

    private static IEnumerable<Drawing> Flatten(Drawing drawing)
        => drawing is DrawingGroup group ? group.Children.SelectMany(Flatten) : new[] { drawing };
}
