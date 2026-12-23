using XiaoheiDesktopPet.Contracts;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Engine;

/// <summary>
/// Pre-caches and freezes all WPF <see cref="Brush"/> and <see cref="Pen"/> instances derived
/// from the active skin, rig palette, and slingshot visuals so the 60fps render loop allocates zero GDI/WPF objects.
/// </summary>
public sealed class FrozenRenderPaletteCache
{
    private string? _cachedSkinId;
    private string? _cachedRigSignature;

    public int SkinRebuildCount { get; private set; }
    public int RigRebuildCount { get; private set; }

    // Skin-derived vector brushes & pens
    public Brush BodyBrush { get; private set; } = Brushes.Black;
    public Brush BodyHighlightBrush { get; private set; } = Brushes.DimGray;
    public Brush MiniBrush { get; private set; } = Brushes.Black;
    public Brush MiniHighlightBrush { get; private set; } = Brushes.DimGray;
    public Brush InnerEarBrush { get; private set; } = Brushes.Wheat;
    public Brush ScleraBrush { get; private set; } = Brushes.White;
    public Brush PupilBrush { get; private set; } = Brushes.Black;
    public Brush BlushBrush { get; private set; } = Brushes.Pink;
    public Brush StripeBrush { get; private set; } = Brushes.SaddleBrown;
    public Brush PatchABrush { get; private set; } = Brushes.Orange;
    public Brush PatchBBrush { get; private set; } = Brushes.Black;
    public Pen OutlinePen { get; private set; }
    public Pen MiniOutlinePen { get; private set; }
    public Pen ClosedEyePen { get; private set; }
    public Pen TailPen { get; private set; }
    public Pen TailOutlinePen { get; private set; }
    public Pen PawHighlightPen { get; private set; }
    public Pen MainStripePen { get; private set; }
    public Pen MiniStripePen { get; private set; }

    // Rig-derived live puppet eye brushes & pens
    public Brush EyelidBrush { get; private set; }
    public Brush IrisBrush { get; private set; }
    public Brush RigPupilBrush { get; private set; }
    public Brush RigBlushBrush { get; private set; }
    public Pen MainLashPen { get; }
    public Pen MiniLashPen { get; }
    public Brush IrisReflectionBrush { get; }
    public Brush SecondaryCatchlightBrush { get; }

    // Static frozen shadow & slingshot brushes/pens
    public Brush ShadowBrush { get; }
    public Brush SlingshotWoodBrush { get; }
    public Pen SlingshotWoodOutline { get; }
    public Pen RubberBackPen { get; }
    public Pen RubberFrontPen { get; }
    public Brush TrajectoryDotBrush { get; }
    public Brush TrajectoryHaloBrush { get; }
    public Pen TrajectoryHaloPen { get; }
    public Pen TrajectoryHitHaloPen { get; }
    public Brush CrateFillBrush { get; }
    public Brush CrateDarkBrush { get; }
    public Brush CrateInnerBrush { get; }
    public Pen CrateBorderPen { get; }
    public Pen CratePlankPen { get; }
    public Brush CrateNailBrush { get; }
    public Pen SlingshotGripPen { get; }
    public Brush SlingshotPouchBrush { get; }
    public Pen SlingshotPouchPen { get; }

    public FrozenRenderPaletteCache()
    {
        OutlinePen = FreezePen(new Pen(Brushes.Black, 2.0));
        MiniOutlinePen = FreezePen(new Pen(Brushes.Black, 1.5));
        ClosedEyePen = FreezePen(new Pen(Brushes.White, 2.2));
        TailPen = CreateRoundPen(Brushes.Black, 8.5);
        TailOutlinePen = CreateRoundPen(Brushes.Black, 11.5);
        PawHighlightPen = CreateRoundPen(Brushes.DimGray, 1.8);
        MainStripePen = CreateRoundPen(Brushes.SaddleBrown, 3.2);
        MiniStripePen = CreateRoundPen(Brushes.SaddleBrown, 2.0);

        EyelidBrush = Freeze(new SolidColorBrush(Color.FromRgb(42, 39, 45)));
        IrisBrush = Freeze(new SolidColorBrush(Color.FromRgb(44, 41, 47)));
        RigPupilBrush = Freeze(new SolidColorBrush(Color.FromRgb(20, 18, 24)));
        RigBlushBrush = Freeze(new SolidColorBrush(Color.FromArgb(125, 255, 143, 163)));

        Brush lashBrush = Freeze(new SolidColorBrush(Color.FromRgb(18, 16, 22)));
        MainLashPen = FreezePen(new Pen(lashBrush, 2.1) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
        MiniLashPen = FreezePen(new Pen(lashBrush, 1.7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
        IrisReflectionBrush = Freeze(new SolidColorBrush(Color.FromArgb(95, 175, 164, 152)));
        SecondaryCatchlightBrush = Freeze(new SolidColorBrush(Color.FromArgb(225, 255, 255, 255)));

        ShadowBrush = Freeze(new SolidColorBrush(Color.FromArgb(46, 15, 18, 28)));
        SlingshotWoodBrush = Freeze(new SolidColorBrush(Color.FromRgb(236, 178, 72)));
        SlingshotWoodOutline = FreezePen(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(145, 92, 32))), 2.2));
        RubberBackPen = FreezePen(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(198, 74, 92))), 4.0)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        });
        RubberFrontPen = FreezePen(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(235, 98, 118))), 4.5)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        });
        TrajectoryDotBrush = Freeze(new SolidColorBrush(Color.FromArgb(195, 245, 102, 126)));
        TrajectoryHaloBrush = Freeze(new SolidColorBrush(Color.FromArgb(145, 15, 18, 28)));
        Brush haloPenBrush = Freeze(new SolidColorBrush(Color.FromArgb(165, 12, 15, 24)));
        TrajectoryHaloPen = FreezePen(new Pen(haloPenBrush, 4.0));
        TrajectoryHitHaloPen = FreezePen(new Pen(haloPenBrush, 5.0));

        CrateFillBrush = Freeze(new SolidColorBrush(Color.FromRgb(166, 110, 62)));
        CrateDarkBrush = Freeze(new SolidColorBrush(Color.FromRgb(118, 72, 36)));
        CrateInnerBrush = Freeze(new SolidColorBrush(Color.FromRgb(186, 128, 74)));
        CrateBorderPen = FreezePen(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(86, 50, 24))), 2.0));
        CratePlankPen = FreezePen(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(120, 74, 38))), 1.6));
        CrateNailBrush = Freeze(new SolidColorBrush(Color.FromRgb(82, 48, 24)));

        SlingshotGripPen = FreezePen(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(126, 76, 38))), 2.0)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        });
        SlingshotPouchBrush = Freeze(new SolidColorBrush(Color.FromRgb(108, 62, 34)));
        SlingshotPouchPen = FreezePen(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(64, 34, 16))), 1.5));
    }

    /// <summary>
    /// Ensures cached frozen brushes and pens match the active skin and optional rig palette.
    /// Returns <c>true</c> if any cache entry was rebuilt; <c>false</c> when reused with zero allocations.
    /// </summary>
    public bool EnsureFor(PetSkin skin, CharacterRigConfig? rig)
    {
        ArgumentNullException.ThrowIfNull(skin);

        bool rebuilt = false;

        if (!string.Equals(_cachedSkinId, skin.Id, StringComparison.Ordinal))
        {
            RebuildSkinResources(skin);
            rebuilt = true;
        }

        if (rig != null)
        {
            string rigSignature = string.Concat(
                rig.EyelidColorHex, "|",
                rig.IrisColorHex, "|",
                rig.PupilColorHex, "|",
                rig.BlushColorHex);

            if (!string.Equals(_cachedRigSignature, rigSignature, StringComparison.Ordinal))
            {
                RebuildRigResources(rig, rigSignature);
                rebuilt = true;
            }
        }

        return rebuilt;
    }

    public void Invalidate()
    {
        _cachedSkinId = null;
        _cachedRigSignature = null;
    }

    private void RebuildSkinResources(PetSkin skin)
    {
        _cachedSkinId = skin.Id;
        SkinRebuildCount++;

        BodyBrush = Freeze(new SolidColorBrush(skin.BodyColor));
        BodyHighlightBrush = Freeze(new SolidColorBrush(
            Color.FromArgb(95, skin.BodyHighlightColor.R, skin.BodyHighlightColor.G, skin.BodyHighlightColor.B)));
        MiniBrush = Freeze(new SolidColorBrush(skin.MiniBlobColor));
        MiniHighlightBrush = Freeze(new SolidColorBrush(
            Color.FromArgb(90, skin.MiniBlobHighlightColor.R, skin.MiniBlobHighlightColor.G, skin.MiniBlobHighlightColor.B)));
        InnerEarBrush = Freeze(new SolidColorBrush(skin.InnerEarColor));
        ScleraBrush = Freeze(new SolidColorBrush(skin.EyeScleraColor));
        PupilBrush = Freeze(new SolidColorBrush(skin.PupilColor));
        BlushBrush = Freeze(new SolidColorBrush(
            Color.FromArgb(145, skin.BlushColor.R, skin.BlushColor.G, skin.BlushColor.B)));
        StripeBrush = Freeze(new SolidColorBrush(skin.StripeColor));
        PatchABrush = Freeze(new SolidColorBrush(skin.PatchColorA));
        PatchBBrush = Freeze(new SolidColorBrush(skin.PatchColorB));

        SolidColorBrush outlineBrush = Freeze(new SolidColorBrush(skin.OutlineColor));
        OutlinePen = FreezePen(new Pen(outlineBrush, 2.2) { LineJoin = PenLineJoin.Round });
        MiniOutlinePen = FreezePen(new Pen(outlineBrush, 1.6) { LineJoin = PenLineJoin.Round });

        double lum = (0.299 * skin.BodyColor.R) + (0.587 * skin.BodyColor.G) + (0.114 * skin.BodyColor.B);
        Color closedEyeColor = lum < 110 ? Colors.White : skin.PupilColor;
        ClosedEyePen = FreezePen(new Pen(Freeze(new SolidColorBrush(closedEyeColor)), 2.3)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        });

        TailPen = CreateRoundPen(BodyBrush, 8.5);
        TailOutlinePen = CreateRoundPen(outlineBrush, 11.5);
        PawHighlightPen = CreateRoundPen(BodyHighlightBrush, 1.8);
        MainStripePen = CreateRoundPen(StripeBrush, 3.2);
        MiniStripePen = CreateRoundPen(StripeBrush, 2.0);
    }

    private void RebuildRigResources(CharacterRigConfig rig, string rigSignature)
    {
        _cachedRigSignature = rigSignature;
        RigRebuildCount++;

        Color eyelidColor = ParseColor(rig.EyelidColorHex, Color.FromRgb(42, 39, 45));
        Color irisColor = ParseColor(rig.IrisColorHex, Color.FromRgb(44, 41, 47));
        Color pupilColor = ParseColor(rig.PupilColorHex, Color.FromRgb(20, 18, 24));
        Color blushColor = ParseColor(rig.BlushColorHex, Color.FromRgb(255, 143, 163));

        EyelidBrush = Freeze(new SolidColorBrush(eyelidColor));
        IrisBrush = Freeze(new SolidColorBrush(irisColor));
        RigPupilBrush = Freeze(new SolidColorBrush(pupilColor));
        RigBlushBrush = Freeze(new SolidColorBrush(Color.FromArgb(125, blushColor.R, blushColor.G, blushColor.B)));
    }

    private static Color ParseColor(string hex, Color fallback)
    {
        try
        {
            object? converted = ColorConverter.ConvertFromString(hex);
            return converted is Color color ? color : fallback;
        }
        catch
        {
            return fallback;
        }
    }

    private static SolidColorBrush Freeze(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }

    private static Pen CreateRoundPen(Brush brush, double thickness)
    {
        return FreezePen(new Pen(brush, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        });
    }

    private static Pen FreezePen(Pen pen)
    {
        pen.Freeze();
        return pen;
    }
}
