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

public sealed class CompanionStackViewTests
{
    private readonly CompanionSessions _sessions = new();
    private readonly CompanionStack _stack = new();
    private readonly PetWorld _world = new();
    private double _now;

    public CompanionStackViewTests()
    {
        _world.UpdateStageBounds(1920, 1080, 1040);
        _world.MainCat.X = 960;
        _world.MainCat.Y = 1040;
    }

    [Theory]
    [InlineData(CompanionState.Thinking, "Đang nghĩ")]
    [InlineData(CompanionState.Coding, "Đang viết code")]
    [InlineData(CompanionState.WaitingApproval, "Chờ bạn duyệt")]
    [InlineData(CompanionState.Done, "Xong")]
    [InlineData(CompanionState.Error, "Gặp lỗi")]
    public void A_badge_says_the_state_the_tool_and_the_project_but_never_the_session_id(
        CompanionState state, string label)
    {
        Report("secret-session-id", state, "my-repo", "claude-code");

        StaThread.Run(() =>
        {
            CompanionStackView view = Follow();

            string text = TextOf(view);
            Assert.Contains(label, text);
            Assert.Contains("Claude", text);
            Assert.Contains("my-repo", text);
            Assert.DoesNotContain("secret", text);
        });
    }

    [Fact]
    public void Every_state_has_its_own_icon_and_color()
    {
        StaThread.Run(() =>
        {
            CompanionState[] states = Enum.GetValues<CompanionState>()
                .Where(state => state != CompanionState.Ended)
                .ToArray();

            var looks = states.Select(CompanionBadgeLook.For).ToArray();

            Assert.Equal(states.Length, looks.Select(look => look.Icon.ToString()).Distinct().Count());
            Assert.Equal(states.Length, looks.Select(look => look.Color).Distinct().Count());
            Assert.Equal(states.Length, looks.Select(look => look.Label).Distinct().Count());
        });
    }

    [Theory]
    [InlineData("codex", "Codex")]
    [InlineData("antigravity", "Antigravity")]
    [InlineData("manual", "Thủ công")]
    [InlineData("some-new-tool", "some-new-tool")]
    public void The_tool_is_named_and_an_unknown_one_stays_readable(string source, string name)
    {
        Report("a", CompanionState.Coding, "demo", source);

        StaThread.Run(() => Assert.Contains(name, TextOf(Follow())));
    }

    [Fact]
    public void A_fifth_waiting_session_is_shown_as_a_count()
    {
        for (int index = 0; index < 6; index++)
        {
            Report($"s{index}", CompanionState.WaitingApproval);
        }

        StaThread.Run(() =>
        {
            CompanionStackView view = Follow();

            Assert.Equal(5, view.ShownAreas().Length);
            Assert.Contains("+2", TextOf(view));
        });
    }

    [Fact]
    public void Nothing_is_built_and_nothing_is_allocated_while_only_the_cat_moves()
    {
        for (int index = 0; index < 4; index++)
        {
            Report($"s{index}", CompanionState.Coding);
        }

        StaThread.Run(() =>
        {
            var view = new CompanionStackView(_stack);
            Walk(view, frames: 100);
            int built = view.BuildCount;

            long before = GC.GetAllocatedBytesForCurrentThread();
            Walk(view, frames: 1000);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.Equal(built, view.BuildCount);
            Assert.Equal(0, allocated);
        });
    }

    [Fact]
    public void Only_a_change_of_state_text_or_dpi_builds_a_badge_again()
    {
        Report("a", CompanionState.Coding);
        Report("b", CompanionState.Coding);

        StaThread.Run(() =>
        {
            CompanionStackView view = Follow();
            Assert.Equal(2, view.BuildCount);

            Report("a", CompanionState.Coding);
            view.Follow(_world, 1.0);
            Assert.Equal(2, view.BuildCount);

            Report("a", CompanionState.Done);
            view.Follow(_world, 1.0);
            Assert.Equal(3, view.BuildCount);

            Report("b", CompanionState.Coding, "other-repo");
            view.Follow(_world, 1.0);
            Assert.Equal(4, view.BuildCount);

            view.Follow(_world, 1.5);
            Assert.Equal(6, view.BuildCount);
        });
    }

    [Fact]
    public void It_shows_what_changed_only_when_the_stage_draws()
    {
        Report("a", CompanionState.Coding);

        StaThread.Run(() =>
        {
            CompanionStackView view = Follow();

            Report("b", CompanionState.Coding);
            Assert.Single(view.ShownAreas());
            view.Follow(_world, 1.0);

            Assert.Equal(2, view.ShownAreas().Length);
        });
    }

    [Fact]
    public void The_privacy_shield_does_not_hide_it()
    {
        Report("a", CompanionState.Coding);
        _world.IsEyeCovered = true;

        StaThread.Run(() => Assert.Single(Follow().ShownAreas()));
    }

    [Fact]
    public void Only_the_badges_themselves_are_in_the_way_of_the_mouse()
    {
        Report("a", CompanionState.Coding);
        Report("b", CompanionState.Coding);

        StaThread.Run(() =>
        {
            CompanionStackView view = Follow();
            Rect[] areas = view.ShownAreas();

            Assert.All(areas, area => Assert.True(view.Covers(Centre(area))));
            Assert.False(view.Covers(new Point(Centre(areas[0]).X, (areas[0].Top + areas[1].Bottom) / 2)));
            Assert.False(view.Covers(new Point(areas[0].Left - 1, Centre(areas[0]).Y)));
            Assert.False(view.IsHitTestVisible);

            _sessions.Clear();
            _stack.Update(_sessions.All);
            view.Follow(_world, 1.0);
            Assert.False(view.Covers(Centre(areas[0])));
        });
    }

    [Fact]
    public void Badges_go_up_from_the_cat_without_covering_it_or_each_other()
    {
        for (int index = 0; index < 4; index++)
        {
            Report($"s{index}", CompanionState.Coding);
        }

        StaThread.Run(() =>
        {
            Rect[] areas = Follow().ShownAreas();

            Assert.True(areas[0].Bottom < CompanionStackPlacement.CatArea(_world).Top);
            for (int index = 1; index < areas.Length; index++)
            {
                Assert.True(areas[index].Bottom < areas[index - 1].Top);
            }
        });
    }

    [Theory]
    [InlineData("a-very-long-project-folder-name-that-goes-on-and-on-and-on-and-on")]
    [InlineData("مشروع-طويل-جدا-باللغة-العربية-مع-English-و-123-مشروع-طويل")]
    [InlineData("プロジェクト名プロジェクト名プロジェクト名プロジェクト名プロジェクト名")]
    [InlineData("Z\u0301\u0302\u0303\u0304\u0305\u0306\u0307\u0308\u0309\u030A\u030B\u030C\u030D\u030E\u030F\u0310")]
    [InlineData("\uFDFD\uFDFD\uFDFD\uFDFD\uFDFD\uFDFD\uFDFD\uFDFD")]
    public void Text_from_an_agent_stays_inside_its_badge(string project)
    {
        Report("a", CompanionState.WaitingApproval, project, new string('x', 200));

        StaThread.Run(() =>
        {
            CompanionStackView view = Follow();

            Rect area = view.ShownAreas().Single();
            Rect drawn = VisualTreeHelper.GetDescendantBounds(view);
            Assert.True(area.Width <= CompanionBadgeLook.MaxWidth);
            Assert.InRange(drawn.Left, area.Left - 1, area.Right);
            Assert.InRange(drawn.Top, area.Top - 1, area.Bottom);
            Assert.True(drawn.Right <= area.Right + 1);
            Assert.True(drawn.Bottom <= area.Bottom + 1);
        });
    }

    private CompanionStackView Follow()
    {
        var view = new CompanionStackView(_stack);
        view.Follow(_world, 1.0);
        return view;
    }

    private void Walk(CompanionStackView view, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            _world.MainCat.X = 800 + ((frame % 200) * 1.3);
            view.Follow(_world, 1.0);
        }
    }

    // The window of the Desk Stage takes the place of the cat.
    [Theory]
    [InlineData(1400, 600, 420, 440)]
    [InlineData(0, 0, 840, 880)]
    [InlineData(1700, 600, 210, 220)]
    public void Around_a_window_the_badges_and_the_note_stay_clear_of_it_and_on_the_screen(
        double left, double top, double width, double height)
    {
        Report("a", CompanionState.Coding);
        var window = new Rect(left, top, width, height);
        var screen = new Rect(0, 0, 1920, 1040);
        var cues = new CompanionCues();
        cues.Show(new CompanionCue(null, new CompanionNote("Done", IsMilestone: false)), 100);

        StaThread.Run(() =>
        {
            var badges = new CompanionStackView(_stack);
            var note = new CompanionNoteView(cues);
            badges.Follow(window, left + (width / 2), screen, 1);
            note.Follow(window, screen, 1, badges.ShownBounds);

            foreach (Rect shown in new[] { badges.ShownBounds, note.ShownArea })
            {
                Assert.True(screen.Contains(shown), shown.ToString());
                Rect overlap = Rect.Intersect(shown, window);
                Assert.True(overlap.IsEmpty || (overlap.Width * overlap.Height == 0), shown.ToString());
            }
        });
    }

    private void Report(string id, CompanionState state, string project = "demo", string source = "manual")
    {
        _sessions.Apply(new CompanionEvent(source, id, state, project), ++_now);
        _stack.Update(_sessions.All);
    }

    private static Point Centre(Rect area) => new(area.Left + (area.Width / 2), area.Top + (area.Height / 2));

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
