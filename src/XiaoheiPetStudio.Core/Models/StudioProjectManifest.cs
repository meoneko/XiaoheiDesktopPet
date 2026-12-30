using System;
using System.Collections.Generic;
using XiaoheiDesktopPet.Contracts;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Root persisted manifest (<c>studio-project.json</c>) for a Studio Project on disk.
/// </summary>
public sealed class StudioProjectManifest
{
    public const int CurrentFormatVersion = 1;
    public const string ManifestFileName = "studio-project.json";
    public const string DefaultCharacterId = "custom-pet";
    public const string DefaultDisplayName = "Nhân vật mới";

    public int FormatVersion { get; init; } = CurrentFormatVersion;
    public string CharacterId { get; init; } = DefaultCharacterId;
    public string DisplayName { get; init; } = DefaultDisplayName;
    public string BadgeColorHex { get; init; } = CharacterPackExportRequest.DefaultBadgeColorHex;
    public DateTimeOffset CreatedUtc { get; init; }
    public DateTimeOffset UpdatedUtc { get; init; }
    public string? RawSourceRelativePath { get; init; }
    public string? RawSourceOriginalFileName { get; init; }
    public ImageCleanupOptions CleanupOptions { get; init; } = new();
    public PartSplitBounds SplitBounds { get; init; } = new();
    public bool EnableAutoSplit { get; init; } = true;
    public CharacterRigConfig RigConfig { get; init; } = new();
    public bool FillEyeSocketsSclera { get; init; } = true;
    public string ScleraColorHex { get; init; } = CharacterPackExportRequest.DefaultScleraColorHex;
    public List<StudioProjectPartOverrideRecord> PartOverrides { get; init; } = new();
    public WalkProjectSettings WalkSettings { get; init; } = new();
}
