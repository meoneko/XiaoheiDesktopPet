namespace XiaoheiDesktopPet.Characters;

/// <summary>
/// Visual theme/fur color definition for the main cat and its mini blobs.
/// Add new entries to <see cref="BuiltInSkins"/> to customize or extend skins easily!
/// </summary>
public sealed class PetSkin
{
    public string Id { get; init; } = "xiaohei";
    public string Name { get; init; } = "Tiểu Hắc";
    public string BadgeColorHex { get; init; } = "#1E1E24";

    public Color BodyColor { get; init; }
    public Color BodyHighlightColor { get; init; }
    public Color OutlineColor { get; init; }
    public Color InnerEarColor { get; init; }
    public Color EyeScleraColor { get; init; }
    public Color PupilColor { get; init; }
    public Color BlushColor { get; init; }
    public Color MiniBlobColor { get; init; }
    public Color MiniBlobHighlightColor { get; init; }

    public bool HasTabbyStripes { get; init; }
    public Color StripeColor { get; init; }

    public bool HasCalicoPatches { get; init; }
    public Color PatchColorA { get; init; }
    public Color PatchColorB { get; init; }

    private static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    /// <summary>
    /// Built-in skins ready to switch at runtime from the bubble menu or tray.
    /// </summary>
    public static IReadOnlyList<PetSkin> BuiltInSkins { get; } = new List<PetSkin>
    {
        new PetSkin
        {
            Id = "xiaohei",
            Name = "Tiểu Hắc (Gốc)",
            BadgeColorHex = "#1E1D23",
            BodyColor = Hex("#1B191E"),
            BodyHighlightColor = Hex("#3A3542"),
            OutlineColor = Hex("#0D0C10"),
            InnerEarColor = Hex("#F5E7CE"),
            EyeScleraColor = Hex("#FFFFFF"),
            PupilColor = Hex("#141218"),
            BlushColor = Hex("#FF8FA3"),
            MiniBlobColor = Hex("#1C1A20"),
            MiniBlobHighlightColor = Hex("#3F3B47")
        },
        new PetSkin
        {
            Id = "mochi",
            Name = "Mochi Trắng",
            BadgeColorHex = "#FFF8F0",
            BodyColor = Hex("#FFFDF9"),
            BodyHighlightColor = Hex("#FFFFFF"),
            OutlineColor = Hex("#5A4B45"),
            InnerEarColor = Hex("#FFB8C6"),
            EyeScleraColor = Hex("#FFFFFF"),
            PupilColor = Hex("#2B2120"),
            BlushColor = Hex("#FF9EB5"),
            MiniBlobColor = Hex("#FFF9F2"),
            MiniBlobHighlightColor = Hex("#FFFFFF")
        },
        new PetSkin
        {
            Id = "ginger",
            Name = "Mèo Cam Mướp",
            BadgeColorHex = "#F59E42",
            BodyColor = Hex("#F7A44C"),
            BodyHighlightColor = Hex("#FFCA82"),
            OutlineColor = Hex("#7A4016"),
            InnerEarColor = Hex("#FFE3C4"),
            EyeScleraColor = Hex("#FFFDF7"),
            PupilColor = Hex("#2D1A0E"),
            BlushColor = Hex("#FF7B7B"),
            MiniBlobColor = Hex("#F29A3E"),
            MiniBlobHighlightColor = Hex("#FFC178"),
            HasTabbyStripes = true,
            StripeColor = Hex("#C96A1B")
        },
        new PetSkin
        {
            Id = "calico",
            Name = "Mèo Tam Thể",
            BadgeColorHex = "#F0C38E",
            BodyColor = Hex("#FFFDF8"),
            BodyHighlightColor = Hex("#FFFFFF"),
            OutlineColor = Hex("#3D322E"),
            InnerEarColor = Hex("#FFC2CC"),
            EyeScleraColor = Hex("#FFFFFF"),
            PupilColor = Hex("#211A18"),
            BlushColor = Hex("#FF9AA8"),
            MiniBlobColor = Hex("#FFF9EE"),
            MiniBlobHighlightColor = Hex("#FFFFFF"),
            HasCalicoPatches = true,
            PatchColorA = Hex("#EE933C"),
            PatchColorB = Hex("#2A262B")
        },
        new PetSkin
        {
            Id = "misty",
            Name = "Xám Anh Lông Ngắn",
            BadgeColorHex = "#8C98A9",
            BodyColor = Hex("#7E8A9C"),
            BodyHighlightColor = Hex("#A4B1C4"),
            OutlineColor = Hex("#363E4A"),
            InnerEarColor = Hex("#E8C4CC"),
            EyeScleraColor = Hex("#FFF6D6"),
            PupilColor = Hex("#20242B"),
            BlushColor = Hex("#F79CB0"),
            MiniBlobColor = Hex("#798596"),
            MiniBlobHighlightColor = Hex("#9EABC0")
        },
        new PetSkin
        {
            Id = "sakura",
            Name = "Sakura Mochi",
            BadgeColorHex = "#FFB3C6",
            BodyColor = Hex("#FFB8CA"),
            BodyHighlightColor = Hex("#FFD6E0"),
            OutlineColor = Hex("#8A4358"),
            InnerEarColor = Hex("#FFF0F3"),
            EyeScleraColor = Hex("#FFFFFF"),
            PupilColor = Hex("#4A1E2E"),
            BlushColor = Hex("#FF6B8E"),
            MiniBlobColor = Hex("#FFAEC2"),
            MiniBlobHighlightColor = Hex("#FFD1DC")
        },
        new PetSkin
        {
            Id = "matcha",
            Name = "Matcha Kem",
            BadgeColorHex = "#95C97B",
            BodyColor = Hex("#8EC474"),
            BodyHighlightColor = Hex("#B7E0A2"),
            OutlineColor = Hex("#39572B"),
            InnerEarColor = Hex("#F3F7DC"),
            EyeScleraColor = Hex("#FFFFFF"),
            PupilColor = Hex("#1F3318"),
            BlushColor = Hex("#FF9E9E"),
            MiniBlobColor = Hex("#86BD6C"),
            MiniBlobHighlightColor = Hex("#AEE096")
        }
    };
}
