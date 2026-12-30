namespace XiaoheiDesktopPet.Characters;

/// <summary>
/// Combines built-in vector skins, optional custom JSON skins, and dynamically discovered character packs
/// into a single runtime skin list for both the Bubble Menu and System Tray.
/// </summary>
public sealed class CharacterSkinRegistry
{
    private readonly IReadOnlyList<PetSkin> _builtInSkins;
    private readonly object _gate = new();
    private IReadOnlyList<PetSkin> _skins = Array.Empty<PetSkin>();

    public CharacterPackManager Packs { get; }

    public IReadOnlyList<PetSkin> Skins
    {
        get
        {
            lock (_gate)
            {
                return _skins;
            }
        }
    }

    public event EventHandler? SkinsChanged;

    public CharacterSkinRegistry(
        CharacterPackManager packManager,
        IReadOnlyList<PetSkin>? builtInSkins = null)
    {
        ArgumentNullException.ThrowIfNull(packManager);
        Packs = packManager;
        _builtInSkins = builtInSkins ?? PetSkin.BuiltInSkins;
        Refresh();
    }

    public CharacterSpritePack? GetPack(string skinId) => Packs.GetPack(skinId);

    // Any index is valid: one past either end wraps around.
    public PetSkin GetSkinAt(int index)
    {
        IReadOnlyList<PetSkin> skins = Skins;
        return skins.Count == 0 ? PetSkin.BuiltInSkins[0] : skins[Wrap(index, skins.Count)];
    }

    public int NormalizeSkinIndex(int index)
    {
        int count = Skins.Count;
        return count == 0 ? 0 : Wrap(index, count);
    }

    private static int Wrap(int index, int count) => ((index % count) + count) % count;

    /// <summary>
    /// Re-scans character packs on disk and rebuilds the available skin catalog.
    /// </summary>
    public void Refresh()
    {
        IReadOnlyList<DiscoveredCharacterPack> discovered = Packs.DiscoverPacks();
        var discoveredById = new Dictionary<string, DiscoveredCharacterPack>(StringComparer.OrdinalIgnoreCase);

        foreach (DiscoveredCharacterPack pack in discovered)
        {
            discoveredById[pack.CharacterId] = pack;
        }

        var merged = new List<PetSkin>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (PetSkin builtIn in _builtInSkins)
        {
            seenIds.Add(builtIn.Id);
            if (discoveredById.TryGetValue(builtIn.Id, out DiscoveredCharacterPack? matchingPack))
            {
                merged.Add(EnrichBuiltInSkin(builtIn, matchingPack));
            }
            else
            {
                merged.Add(builtIn);
            }
        }

        foreach (DiscoveredCharacterPack pack in discovered)
        {
            if (seenIds.Add(pack.CharacterId))
            {
                merged.Add(CreateSkinFromPack(pack));
            }
        }

        lock (_gate)
        {
            _skins = merged;
        }

        SkinsChanged?.Invoke(this, EventArgs.Empty);
    }

    private static PetSkin EnrichBuiltInSkin(PetSkin builtIn, DiscoveredCharacterPack pack)
    {
        bool hasCustomDisplayName = !string.IsNullOrWhiteSpace(pack.Animation?.DisplayName);
        bool hasCustomBadge = !string.IsNullOrWhiteSpace(pack.Animation?.BadgeColorHex);

        if (!hasCustomDisplayName && !hasCustomBadge)
        {
            return builtIn;
        }

        return new PetSkin
        {
            Id = builtIn.Id,
            Name = hasCustomDisplayName ? pack.DisplayName : builtIn.Name,
            BadgeColorHex = hasCustomBadge ? pack.BadgeColorHex : builtIn.BadgeColorHex,
            BodyColor = builtIn.BodyColor,
            BodyHighlightColor = builtIn.BodyHighlightColor,
            OutlineColor = builtIn.OutlineColor,
            InnerEarColor = builtIn.InnerEarColor,
            EyeScleraColor = builtIn.EyeScleraColor,
            PupilColor = builtIn.PupilColor,
            BlushColor = builtIn.BlushColor,
            MiniBlobColor = builtIn.MiniBlobColor,
            MiniBlobHighlightColor = builtIn.MiniBlobHighlightColor,
            HasTabbyStripes = builtIn.HasTabbyStripes,
            StripeColor = builtIn.StripeColor,
            HasCalicoPatches = builtIn.HasCalicoPatches,
            PatchColorA = builtIn.PatchColorA,
            PatchColorB = builtIn.PatchColorB
        };
    }

    private static PetSkin CreateSkinFromPack(DiscoveredCharacterPack pack)
    {
        Color bodyColor = ParseColor(pack.BadgeColorHex, Color.FromRgb(42, 39, 45));
        Color pupilColor = ParseColor(pack.Rig.PupilColorHex, Color.FromRgb(20, 18, 24));
        Color blushColor = ParseColor(pack.Rig.BlushColorHex, Color.FromRgb(255, 143, 163));

        return new PetSkin
        {
            Id = pack.CharacterId,
            Name = pack.DisplayName,
            BadgeColorHex = pack.BadgeColorHex,
            BodyColor = bodyColor,
            BodyHighlightColor = Lighten(bodyColor, 32),
            OutlineColor = Darken(bodyColor, 40),
            InnerEarColor = Color.FromRgb(245, 231, 206),
            EyeScleraColor = Colors.White,
            PupilColor = pupilColor,
            BlushColor = blushColor,
            MiniBlobColor = bodyColor,
            MiniBlobHighlightColor = Lighten(bodyColor, 32)
        };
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

    private static Color Lighten(Color color, byte delta)
    {
        byte r = (byte)Math.Min(255, color.R + delta);
        byte g = (byte)Math.Min(255, color.G + delta);
        byte b = (byte)Math.Min(255, color.B + delta);
        return Color.FromRgb(r, g, b);
    }

    private static Color Darken(Color color, byte delta)
    {
        byte r = (byte)Math.Max(0, color.R - delta);
        byte g = (byte)Math.Max(0, color.G - delta);
        byte b = (byte)Math.Max(0, color.B - delta);
        return Color.FromRgb(r, g, b);
    }
}
