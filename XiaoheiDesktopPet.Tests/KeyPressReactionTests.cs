using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class KeyPressReactionTests
{
    private const int PressesUntilAMiniReacts = 60;
    private const double TypingBounceSeconds = 0.16;
    private const double MinHappySeconds = 0.35;
    private const double CatSquashX = 1.13;
    private const double CatSquashY = 0.88;
    private const double MiniSquashX = 1.14;
    private const double MiniSquashY = 0.86;
    private const double JustUnderThrottleSeconds = 0.040;
    private const double RestOfThrottleSeconds = 0.006;

    [Fact]
    public void Key_press_bounces_and_squashes_the_main_cat_and_pops_a_particle_without_text()
    {
        PetWorld world = CreateSilentWorld();
        world.MainCat.State = PetState.Sleeping;

        world.OnGlobalKeyPressed();

        Assert.Equal(PetState.Idle, world.MainCat.State);
        Assert.Equal(TypingBounceSeconds, world.MainCat.TypingBounceTimer);
        Assert.Equal(CatSquashX, world.MainCat.ScaleX);
        Assert.Equal(CatSquashY, world.MainCat.ScaleY);
        Assert.True(world.MainCat.HappyTimer >= MinHappySeconds);
        Assert.Equal(string.Empty, Assert.Single(KeyPops(world)).Text);
    }

    [Fact]
    public void Repeated_key_presses_make_a_mini_blob_squash()
    {
        PetWorld world = CreateSilentWorld();
        bool miniSquashed = false;

        for (int press = 0; (press < PressesUntilAMiniReacts) && !miniSquashed; press++)
        {
            AdvancePastThrottle(world);
            world.OnGlobalKeyPressed();
            miniSquashed = world.Pets.Any(pet =>
                (pet.Kind == PetKind.MiniBlob) && (pet.ScaleX == MiniSquashX) && (pet.ScaleY == MiniSquashY));
        }

        Assert.True(miniSquashed);
    }

    [Fact]
    public void Key_presses_within_45_ms_react_only_once()
    {
        PetWorld world = CreateSilentWorld();

        world.OnGlobalKeyPressed();
        world.Step(JustUnderThrottleSeconds);
        world.OnGlobalKeyPressed();

        Assert.Single(KeyPops(world));

        world.Step(RestOfThrottleSeconds);
        world.OnGlobalKeyPressed();

        Assert.Equal(2, KeyPops(world).Count());
    }

    [Fact]
    public void Every_key_particle_is_rendered_as_the_same_frozen_paw_without_any_glyphs()
    {
        PetWorld world = CreateSilentWorld();
        world.OnGlobalKeyPressed();
        AdvancePastThrottle(world);
        world.OnGlobalKeyPressed();

        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            new PetRenderer().Render(dc, world, dpiScale: 1.0);
        }

        Drawing[] drawings = Flatten(VisualTreeHelper.GetDrawing(visual)).ToArray();
        Assert.Empty(drawings.OfType<GlyphRunDrawing>());
        Assert.True(PawIcon.Shape.IsFrozen);
        Assert.Equal(2, drawings.OfType<GeometryDrawing>().Count(d => ReferenceEquals(d.Geometry, PawIcon.Shape)));
    }

    private static PetWorld CreateSilentWorld()
    {
        var world = new PetWorld();
        world.Sound.Enabled = false;
        AdvancePastThrottle(world);
        return world;
    }

    // Step caps each tick at 40 ms, so two ticks are needed to clear the 45 ms reaction throttle.
    private static void AdvancePastThrottle(PetWorld world)
    {
        world.Step(0.030);
        world.Step(0.030);
    }

    private static IEnumerable<Particle> KeyPops(PetWorld world)
        => world.Particles.Where(particle => particle.Kind == ParticleKind.KeyPop);

    private static IEnumerable<Drawing> Flatten(Drawing drawing)
        => drawing is DrawingGroup group ? group.Children.SelectMany(Flatten) : new[] { drawing };
}
