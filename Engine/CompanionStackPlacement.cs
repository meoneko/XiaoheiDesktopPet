using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Engine;

public static class CompanionStackPlacement
{
    public const double ScreenMargin = 6;
    public const double CatGap = 8;
    public const double Slack = 24;

    // Taller and wider than any sprite of the pose, so a change of sprite does not move the stack.
    private const double CatHeightPerRadius = 2.6;
    private const double CatHalfWidthPerRadius = 1.5;
    private const double MiniHeightPerRadius = 2.4;
    private const double HeadHeightPerRadius = 2.15;
    private const double MiniStepPerRadius = 1.48;

    public static CompanionStackSpot Place(Rect cat, Size stack, Rect screen, CompanionStackSide previous)
    {
        double centre = cat.Left + (cat.Width / 2);
        // Coming back above takes more room than staying there, or it would flip where the room runs out.
        double needed = stack.Height + ((previous == CompanionStackSide.Above) ? 0 : Slack);
        if ((cat.Top - CatGap - (screen.Top + ScreenMargin)) >= needed)
        {
            double aboveLeft = Fit(centre - (stack.Width / 2), stack.Width, screen.Left, screen.Right);
            var above = new Rect(aboveLeft, cat.Top - CatGap - stack.Height, stack.Width, stack.Height);
            return new CompanionStackSpot(CompanionStackSide.Above, above);
        }

        CompanionStackSide side = SideBeside(cat, stack.Width, screen, previous);
        double wanted = side == CompanionStackSide.Left ? cat.Left - CatGap - stack.Width : cat.Right + CatGap;
        var beside = new Rect(
            Fit(wanted, stack.Width, screen.Left, screen.Right),
            Fit(cat.Bottom - stack.Height, stack.Height, screen.Top, screen.Bottom),
            stack.Width,
            stack.Height);
        return new CompanionStackSpot(side, beside);
    }

    public static double BadgeLeft(CompanionStackSpot spot, double catX, double width, Rect screen)
    {
        return spot.Side switch
        {
            CompanionStackSide.Left => spot.Area.Right - width,
            CompanionStackSide.Right => spot.Area.Left,
            _ => Fit(catX - (width / 2), width, screen.Left, screen.Right)
        };
    }

    // Worked out from the cat and the number of minis on it, not from where they are drawn: the tower bobs with
    // every squash of the cat, and the stack would bob with it.
    public static Rect CatArea(PetWorld world)
    {
        PetEntity cat = world.MainCat;
        double radius = cat.EffectiveRadius;
        double top = cat.Y - (radius * CatHeightPerRadius);
        IReadOnlyList<PetEntity> pets = world.Pets;
        for (int index = 0; index < pets.Count; index++)
        {
            PetEntity pet = pets[index];
            if (pet.State == PetState.Stacked)
            {
                double feet = cat.Y - (radius * HeadHeightPerRadius)
                    - (pet.StackIndex * pet.EffectiveRadius * MiniStepPerRadius);
                top = Math.Min(top, feet - (pet.EffectiveRadius * MiniHeightPerRadius));
            }
        }

        double halfWidth = radius * CatHalfWidthPerRadius;
        return new Rect(cat.X - halfWidth, top, halfWidth * 2, Math.Max(0, cat.Y - top));
    }

    public static Rect ScreenOf(PetWorld world, IReadOnlyList<MonitorFloorBand> screens)
    {
        PetEntity cat = world.MainCat;
        MonitorFloorBand band = world.GetMonitorBandAt(cat.X);
        // The world picks a screen by X alone, which is the wrong one for screens above each other.
        double middle = cat.Y - cat.EffectiveRadius;
        double nearest = double.PositiveInfinity;
        for (int index = 0; index < screens.Count; index++)
        {
            MonitorFloorBand screen = screens[index];
            if ((cat.X < screen.Left) || (cat.X > screen.Right))
            {
                continue;
            }

            double distance = Math.Max(0, Math.Max(screen.Top - middle, middle - screen.FloorY));
            if (distance < nearest)
            {
                nearest = distance;
                band = screen;
            }
        }

        return new Rect(band.Left, band.Top, Math.Max(0, band.Right - band.Left), Math.Max(0, band.FloorY - band.Top));
    }

    private static CompanionStackSide SideBeside(Rect cat, double width, Rect screen, CompanionStackSide previous)
    {
        double left = cat.Left - CatGap - (screen.Left + ScreenMargin);
        double right = screen.Right - ScreenMargin - (cat.Right + CatGap);
        return previous switch
        {
            CompanionStackSide.Left when (left >= width) || (right < left + Slack) => CompanionStackSide.Left,
            CompanionStackSide.Right when (right >= width) || (left < right + Slack) => CompanionStackSide.Right,
            _ => left > right ? CompanionStackSide.Left : CompanionStackSide.Right
        };
    }

    private static double Fit(double start, double length, double from, double to)
        => Math.Max(from + ScreenMargin, Math.Min(start, to - ScreenMargin - length));
}
