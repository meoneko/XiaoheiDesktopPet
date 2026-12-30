using System.IO;
using System.Text.Json;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Optional JSON skin loader. If a "custom_skins.json" file is placed next to the executable,
/// users can define extra fur color palettes without recompiling the C# project.
/// </summary>
public static class SkinLoader
{
    private sealed class SkinDto
    {
        public string Id { get; set; } = "custom";
        public string Name { get; set; } = "Custom Skin";
        public string BodyColor { get; set; } = "#1B191E";
        public string BodyHighlightColor { get; set; } = "#3A3542";
        public string OutlineColor { get; set; } = "#0D0C10";
        public string InnerEarColor { get; set; } = "#F5E7CE";
        public string EyeScleraColor { get; set; } = "#FFFFFF";
        public string PupilColor { get; set; } = "#141218";
        public string BlushColor { get; set; } = "#FF8FA3";
        public string MiniBlobColor { get; set; } = "#1C1A20";
        public string MiniBlobHighlightColor { get; set; } = "#3F3B47";
        public bool HasTabbyStripes { get; set; }
        public string StripeColor { get; set; } = "#C96A1B";
        public bool HasCalicoPatches { get; set; }
        public string PatchColorA { get; set; } = "#EE933C";
        public string PatchColorB { get; set; } = "#2A262B";
    }

    public static List<PetSkin> LoadCustomSkins()
    {
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "custom_skins.json");
            return File.Exists(path) ? Parse(File.ReadAllText(path)) : new List<PetSkin>();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new List<PetSkin>();
        }
    }

    public static List<PetSkin> Parse(string json)
    {
        var result = new List<PetSkin>();
        try
        {
            var dtos = JsonSerializer.Deserialize<List<SkinDto>>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (dtos == null)
                return result;

            foreach (var d in dtos.Where(d => !string.IsNullOrWhiteSpace(d?.Id)))
            {
                result.Add(new PetSkin
                {
                    Id = d.Id,
                    Name = string.IsNullOrWhiteSpace(d.Name) ? d.Id : d.Name,
                    BadgeColorHex = d.BodyColor,
                    BodyColor = ParseColor(d.BodyColor, Colors.Black),
                    BodyHighlightColor = ParseColor(d.BodyHighlightColor, Colors.DimGray),
                    OutlineColor = ParseColor(d.OutlineColor, Colors.Black),
                    InnerEarColor = ParseColor(d.InnerEarColor, Colors.Wheat),
                    EyeScleraColor = ParseColor(d.EyeScleraColor, Colors.White),
                    PupilColor = ParseColor(d.PupilColor, Colors.Black),
                    BlushColor = ParseColor(d.BlushColor, Colors.Pink),
                    MiniBlobColor = ParseColor(d.MiniBlobColor, Colors.Black),
                    MiniBlobHighlightColor = ParseColor(d.MiniBlobHighlightColor, Colors.DimGray),
                    HasTabbyStripes = d.HasTabbyStripes,
                    StripeColor = ParseColor(d.StripeColor, Colors.SaddleBrown),
                    HasCalicoPatches = d.HasCalicoPatches,
                    PatchColorA = ParseColor(d.PatchColorA, Colors.Orange),
                    PatchColorB = ParseColor(d.PatchColorB, Colors.Black)
                });
            }
        }
        catch
        {
            // Ignore malformed user JSON safely so the app always launches.
        }

        return result;
    }

    private static Color ParseColor(string hex, Color fallback)
    {
        try
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }
        catch
        {
            return fallback;
        }
    }
}
