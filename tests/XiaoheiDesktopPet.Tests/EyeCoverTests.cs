using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class EyeCoverTests
{
    // An arm, a paw and three toes for each of the two eyes.
    private const int ShapesPerPet = 10;

    public static IEnumerable<object[]> Poses()
    {
        foreach (string skin in new[] { "xiaohei", "mochi", "calico" })
        {
            foreach (PetState state in Enum.GetValues<PetState>().Where(state => state != PetState.Merged))
            {
                yield return new object[] { skin, state, 1.0 };
                yield return new object[] { skin, state, -1.0 };
            }
        }
    }

    [Theory]
    [MemberData(nameof(Poses))]
    public void Every_cat_of_every_character_covers_its_eyes_in_every_pose(string skinId, PetState state, double facing)
    {
        PetWorld world = WorldWith(skinId, state, facing);
        world.IsEyeCovered = true;
        var renderer = new PetRenderer();

        Drawing[] drawings = Render(renderer, world);

        Assert.Equal(ShapesPerPet * world.Pets.Count, CoverShapes(drawings, renderer));
    }

    [Theory]
    [InlineData("xiaohei")]
    [InlineData("mochi")]
    public void With_the_shield_down_no_cat_covers_its_eyes(string skinId)
    {
        PetWorld world = WorldWith(skinId, PetState.Idle, facing: 1);
        var renderer = new PetRenderer();

        Drawing[] drawings = Render(renderer, world);

        Assert.Equal(0, CoverShapes(drawings, renderer));
    }

    private static PetWorld WorldWith(string skinId, PetState state, double facing)
    {
        var world = new PetWorld();
        int index = SpritePackLoader.Skins.ToList().FindIndex(skin => skin.Id == skinId);
        Assert.True(index >= 0, skinId);
        world.SelectSkin(index);
        foreach (PetEntity pet in world.Pets)
        {
            pet.State = state;
            pet.Facing = facing;
        }

        return world;
    }

    private static Drawing[] Render(PetRenderer renderer, PetWorld world)
    {
        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            renderer.Render(dc, world, dpiScale: 1.0);
        }

        return Flatten(VisualTreeHelper.GetDrawing(visual)).ToArray();
    }

    private static int CoverShapes(Drawing[] drawings, PetRenderer renderer)
        => drawings.OfType<GeometryDrawing>().Count(d => ReferenceEquals(d.Brush, renderer.EyeCoverBrush));

    private static IEnumerable<Drawing> Flatten(Drawing drawing)
        => drawing is DrawingGroup group ? group.Children.SelectMany(Flatten) : new[] { drawing };
}
