using System.Collections.Generic;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Input contract for exporting a complete character pack directory atomically.
/// </summary>
public sealed class CharacterPackExportRequest
{
    public const string DefaultBadgeColorHex = "#1E1D23";
    public const string DefaultScleraColorHex = "#FFFFFF";

    public string CharacterId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string BadgeColorHex { get; init; } = DefaultBadgeColorHex;
    public string OutputRootDirectory { get; init; } = string.Empty;

    /// <summary>
    /// Optional single raw solid-background character image. Exported as main_idle.png
    /// unless overridden in <see cref="PartOverrides"/>.
    /// </summary>
    public SKBitmap? RawSourceImage { get; init; }

    /// <summary>
    /// Optional individual pre-split PNG part overrides keyed by canonical part kind.
    /// </summary>
    public IReadOnlyDictionary<CharacterPartKind, PartImageSource>? PartOverrides { get; init; }

    /// <summary>
    /// Optional visual split bounds. When provided alongside <see cref="RawSourceImage"/>,
    /// slices the cleaned character into articulated parts (overridden by <see cref="PartOverrides"/>).
    /// </summary>
    public PartSplitBounds? SplitBounds { get; init; }

    public CharacterRigConfig RigConfig { get; init; } = new();
    public bool FillEyeSocketsSclera { get; init; } = true;
    public string ScleraColorHex { get; init; } = DefaultScleraColorHex;
    public WalkSheetConfig? WalkSheet { get; init; }

    /// <summary>
    /// Optional baked horizontal walk sprite sheet bitmap exported alongside <see cref="WalkSheet"/>.
    /// </summary>
    public SKBitmap? WalkSheetBitmap { get; init; }

    public ImageCleanupOptions CleanupOptions { get; init; } = new();
}
