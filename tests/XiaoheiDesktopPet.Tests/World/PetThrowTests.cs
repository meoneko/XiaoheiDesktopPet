using System.Windows;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class PetThrowTests
{
    private const double Frame = 1.0 / 60.0;
    private const double PixelsPerFrame = 10;
    private const int DragFrames = 20;

    // Alone, so that no blob bumps into the cat.
    private readonly PetWorld _world = TestSkins.World(miniCount: 0);
    private Point _hand;

    private PetEntity Cat => _world.MainCat;

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void A_dragged_cat_that_is_let_go_flies_on_the_way_it_was_moving(int direction)
    {
        DragUpAndTo(direction);

        _world.EndPointerInteraction(wasClickWithoutDrag: false);
        double releasedX = Cat.X;
        Wait(frames: 10);

        Assert.Equal(PetState.Flying, Cat.State);
        Assert.True((Cat.X - releasedX) * direction > 20, $"It moved {Cat.X - releasedX:F1}.");
    }

    // The window reports no mouse moves while the hand is still.
    [Fact]
    public void A_cat_held_still_before_it_is_let_go_drops_straight_down()
    {
        DragUpAndTo(direction: -1);
        Wait(frames: 12);

        _world.EndPointerInteraction(wasClickWithoutDrag: false);
        double releasedX = Cat.X;
        Wait(frames: 10);

        Assert.Equal(PetState.Flying, Cat.State);
        Assert.Equal(releasedX, Cat.X);
    }

    private void DragUpAndTo(int direction)
    {
        Cat.X = _world.StageWidth / 2;
        _hand = new Point(Cat.X, Cat.CenterY);
        _world.BeginPointerInteraction(Cat, _hand, shiftHeld: false);
        for (int frame = 0; frame < DragFrames; frame++)
        {
            _hand.Offset(direction * PixelsPerFrame, -PixelsPerFrame);
            _world.UpdatePointerInteraction(_hand, Frame);
            _world.Step(Frame);
        }
    }

    private void Wait(int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            _world.Step(Frame);
        }
    }
}
