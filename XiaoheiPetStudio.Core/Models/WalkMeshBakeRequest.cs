using SkiaSharp;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Input parameters for Mesh/Bone walk cycle baking from a single side-view character image.
/// </summary>
public sealed class WalkMeshBakeRequest
{
    public const int MinFrameCount = 8;
    public const int MaxFrameCount = 12;
    public const int DefaultFrameCount = 10;
    public const int DefaultFps = 12;
    public const int DefaultFrameWidth = 220;
    public const int DefaultFrameHeight = 180;
    public const string DefaultOutputFileName = "walk_sheet.png";

    public required SKBitmap SourceImage { get; init; }
    public WalkBoneRig BoneRig { get; init; } = new();
    public GaitProfile GaitProfile { get; init; } = GaitProfile.CreateDefault();
    public int FrameCount { get; init; } = DefaultFrameCount;
    public int Fps { get; init; } = DefaultFps;
    public int FrameWidth { get; init; } = DefaultFrameWidth;
    public int FrameHeight { get; init; } = DefaultFrameHeight;
    public bool RequiresBackgroundRemoval { get; init; } = true;
    public bool EyeTrackingInWalk { get; init; }
    public WalkEyeSocketSpec EyeSockets { get; init; } = new();
    public ImageCleanupOptions CleanupOptions { get; init; } = new();
    public string OutputFileName { get; init; } = DefaultOutputFileName;
}
