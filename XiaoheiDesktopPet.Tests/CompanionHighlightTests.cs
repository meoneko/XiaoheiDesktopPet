using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using XiaoheiDesktopPet.UI;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class CompanionHighlightTests
{
    private readonly CompanionSessions _sessions = new();
    private readonly CompanionStack _stack;
    private readonly PetWorld _world = new();
    private double _now = 100;

    public CompanionHighlightTests()
    {
        _stack = new CompanionStack(() => _now);
        _world.UpdateStageBounds(1920, 1080, 1040);
    }

    [Theory]
    [InlineData(CompanionState.WaitingApproval, true)]
    [InlineData(CompanionState.Done, true)]
    [InlineData(CompanionState.Error, true)]
    [InlineData(CompanionState.Thinking, false)]
    [InlineData(CompanionState.Coding, false)]
    public void Only_a_state_that_calls_for_the_user_is_highlighted(CompanionState state, bool isHighlighted)
    {
        Report(state);

        Assert.Equal(isHighlighted, IsHighlighted());
    }

    [Fact]
    public void The_highlight_ends_by_itself_and_a_repeated_event_does_not_start_it_again()
    {
        Report(CompanionState.WaitingApproval);
        _now += CompanionStack.HighlightSeconds - 0.1;
        Assert.True(IsHighlighted());

        _now += 0.1;
        Assert.False(IsHighlighted());
        Report(CompanionState.WaitingApproval);

        Assert.False(IsHighlighted());
    }

    [Fact]
    public void Entering_the_state_again_highlights_again()
    {
        Report(CompanionState.WaitingApproval);
        _now += 60;
        Report(CompanionState.Coding);
        Report(CompanionState.WaitingApproval);

        Assert.True(IsHighlighted());
    }

    // Time that passed while nothing was drawn counts, so nothing old lights up when drawing resumes.
    [Fact]
    public void A_badge_drawn_long_after_the_change_is_not_highlighted()
    {
        Report(CompanionState.WaitingApproval);
        _now += 60;

        StaThread.Run(() => Assert.NotSame(Look().Brush, PillFill(Follow(new CompanionStackView(_stack)))));
    }

    // The whole pill turns from dark to light, which is seen without telling colors apart.
    [Fact]
    public void A_highlighted_badge_turns_from_dark_to_light_and_is_built_only_when_that_changes()
    {
        Report(CompanionState.WaitingApproval);

        StaThread.Run(() =>
        {
            CompanionStackView view = Follow(new CompanionStackView(_stack));
            Brush lit = PillFill(view);
            double litWidth = view.ShownAreas()[0].Width;
            Follow(view);
            Assert.Equal(1, view.BuildCount);

            _now += CompanionStack.HighlightSeconds;
            Follow(view);
            Follow(view);

            Assert.Equal(2, view.BuildCount);
            Assert.Same(Look().Brush, lit);
            Assert.True(Luminance(lit) > Luminance(PillFill(view)) + 100);
            Assert.Equal(litWidth, view.ShownAreas()[0].Width);
        });
    }

    private bool IsHighlighted() => _stack.IsHighlighted(_stack.Badges.Single());

    private void Report(CompanionState state)
    {
        _sessions.Apply(new CompanionEvent("manual", "a", state, "demo"), _now);
        _stack.Update(_sessions.All);
    }

    private CompanionStackView Follow(CompanionStackView view)
    {
        view.Follow(_world, 1.0);
        return view;
    }

    private static CompanionBadgeLook Look() => CompanionBadgeLook.For(CompanionState.WaitingApproval);

    private static Brush PillFill(CompanionStackView view)
        => Flatten(VisualTreeHelper.GetDrawing((Visual)VisualTreeHelper.GetChild(view, 0)))
            .OfType<GeometryDrawing>()
            .First(drawing => drawing.Brush != null)
            .Brush;

    private static double Luminance(Brush brush)
    {
        Color color = ((SolidColorBrush)brush).Color;
        return (0.299 * color.R) + (0.587 * color.G) + (0.114 * color.B);
    }

    private static IEnumerable<Drawing> Flatten(Drawing drawing)
        => drawing is DrawingGroup group ? group.Children.SelectMany(Flatten) : new[] { drawing };
}
