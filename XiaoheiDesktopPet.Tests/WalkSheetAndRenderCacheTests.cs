using System;
using System.IO;
using System.Windows.Media.Imaging;
using XiaoheiDesktopPet.Contracts;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

/// <summary>
/// Headless tests for Ticket 03: walk-sheet frame slicing, bounds validation,
/// eyeTrackingInWalk metadata handling, and frozen brush/pen cache reuse.
/// </summary>
public sealed class WalkSheetAndRenderCacheTests : IDisposable
{
    private readonly string _tempRoot;

    public WalkSheetAndRenderCacheTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "xiaohei-ticket03-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }
        catch
        {
            // Ignore temp cleanup errors.
        }
    }

    [Fact]
    public void Walk_sheet_slicer_slices_horizontal_strip_into_frozen_cropped_frames()
    {
        string sheetPath = Path.Combine(_tempRoot, "walk_sheet.png");
        TestPngFactory.WriteSolidPng(sheetPath, width: 800, height: 120);

        BitmapSource sheet = LoadBitmap(sheetPath);
        var config = new WalkSheetConfig
        {
            File = "walk_sheet.png",
            FrameCount = 8,
            Fps = 12,
            FrameWidth = 100,
            FrameHeight = 120
        };

        var frames = WalkSheetSlicer.SliceFrames(sheet, config);

        Assert.Equal(8, frames.Count);
        foreach (BitmapSource frame in frames)
        {
            Assert.Equal(100, frame.PixelWidth);
            Assert.Equal(120, frame.PixelHeight);
            Assert.True(frame.IsFrozen);
        }
    }

    [Fact]
    public void Walk_sheet_slicer_handles_downscaled_sheet_and_invalid_bounds_gracefully()
    {
        string sheetPath = Path.Combine(_tempRoot, "walk_sheet_small.png");
        TestPngFactory.WriteSolidPng(sheetPath, width: 400, height: 100);
        BitmapSource sheet = LoadBitmap(sheetPath);

        // Metadata declares larger native dimensions than the decoded sheet (e.g. after DecodePixelHeight cap)
        var downscaledConfig = new WalkSheetConfig
        {
            FrameCount = 4,
            FrameWidth = 200,
            FrameHeight = 200
        };

        var downscaledFrames = WalkSheetSlicer.SliceFrames(sheet, downscaledConfig);
        Assert.Equal(4, downscaledFrames.Count);
        Assert.All(downscaledFrames, f =>
        {
            Assert.Equal(100, f.PixelWidth);
            Assert.Equal(100, f.PixelHeight);
            Assert.True(f.IsFrozen);
        });

        // Invalid frame count returns empty instead of throwing
        Assert.Empty(WalkSheetSlicer.SliceFrames(sheet, new WalkSheetConfig { FrameCount = 0 }));
        Assert.Empty(WalkSheetSlicer.SliceFrames(sheet, new WalkSheetConfig { FrameCount = -3 }));
        Assert.Empty(WalkSheetSlicer.SliceFrames(sheet, new WalkSheetConfig { FrameCount = 1000 }));
    }

    [Fact]
    public void Walk_sheet_playback_synchronizes_frame_index_to_movement_and_fps()
    {
        int index0 = WalkSheetPlayback.SelectFrameIndex(walkPhase: 0.0, frameCount: 10, fps: 12);
        int index1 = WalkSheetPlayback.SelectFrameIndex(walkPhase: 1.0, frameCount: 10, fps: 12);
        int indexFasterFps = WalkSheetPlayback.SelectFrameIndex(walkPhase: 1.0, frameCount: 10, fps: 24);
        int indexNegative = WalkSheetPlayback.SelectFrameIndex(walkPhase: -2.5, frameCount: 10, fps: 12);

        Assert.Equal(0, index0);
        Assert.InRange(index1, 0, 9);
        Assert.True(indexFasterFps > index1);
        Assert.InRange(indexNegative, 0, 9);
    }

    [Fact]
    public void Walk_sheet_eye_tracking_returns_frame_eyes_only_when_enabled_and_in_bounds()
    {
        var eyes = new[]
        {
            new WalkFrameEyeSocket { LeftX = 0.60, LeftY = 0.35, RightX = 0.76, RightY = 0.35, Rx = 0.05, Ry = 0.06 },
            new WalkFrameEyeSocket { LeftX = 0.62, LeftY = 0.36, RightX = 0.78, RightY = 0.36, Rx = 0.05, Ry = 0.06 }
        };

        var enabledConfig = new WalkSheetConfig
        {
            FrameCount = 2,
            EyeTrackingInWalk = true,
            FrameEyes = eyes
        };

        Assert.True(WalkSheetPlayback.TryGetFrameEyeSocket(enabledConfig, 1, out WalkFrameEyeSocket? socket));
        Assert.NotNull(socket);
        Assert.Equal(0.62, socket.LeftX, precision: 4);

        // Out of bounds index returns false safely
        Assert.False(WalkSheetPlayback.TryGetFrameEyeSocket(enabledConfig, 5, out _));
        Assert.False(WalkSheetPlayback.TryGetFrameEyeSocket(enabledConfig, -1, out _));

        // Disabled eyeTrackingInWalk returns false even when frameEyes exist
        var disabledConfig = new WalkSheetConfig
        {
            FrameCount = 2,
            EyeTrackingInWalk = false,
            FrameEyes = eyes
        };

        Assert.False(WalkSheetPlayback.TryGetFrameEyeSocket(disabledConfig, 0, out WalkFrameEyeSocket? disabledSocket));
        Assert.Null(disabledSocket);
    }

    [Fact]
    public void Frozen_render_palette_cache_freezes_and_reuses_brushes_and_pens_until_skin_or_rig_changes()
    {
        var cache = new FrozenRenderPaletteCache();
        PetSkin skinA = PetSkin.BuiltInSkins[0];
        PetSkin skinB = PetSkin.BuiltInSkins[1];
        var rigV1 = new CharacterRigConfig { EyelidColorHex = "#2A272D", IrisColorHex = "#2C292F" };
        var rigV2 = new CharacterRigConfig { EyelidColorHex = "#554433", IrisColorHex = "#2C292F" };

        Assert.True(cache.EnsureFor(skinA, rigV1));
        Assert.Equal(1, cache.SkinRebuildCount);
        Assert.Equal(1, cache.RigRebuildCount);

        Assert.True(cache.BodyBrush.IsFrozen);
        Assert.True(cache.OutlinePen.IsFrozen);
        Assert.True(cache.TailPen.IsFrozen);
        Assert.True(cache.EyelidBrush.IsFrozen);
        Assert.True(cache.MainLashPen.IsFrozen);
        Assert.True(cache.SlingshotWoodOutline.IsFrozen);
        Assert.True(cache.CrateBorderPen.IsFrozen);

        var bodyBrushRef = cache.BodyBrush;
        var eyelidBrushRef = cache.EyelidBrush;

        // Calling again with identical skin + rig performs zero rebuilds and reuses exact references
        Assert.False(cache.EnsureFor(skinA, rigV1));
        Assert.Equal(1, cache.SkinRebuildCount);
        Assert.Equal(1, cache.RigRebuildCount);
        Assert.Same(bodyBrushRef, cache.BodyBrush);
        Assert.Same(eyelidBrushRef, cache.EyelidBrush);

        // Hot-reloading rig.json with a changed hex color rebuilds rig brushes only
        Assert.True(cache.EnsureFor(skinA, rigV2));
        Assert.Equal(1, cache.SkinRebuildCount);
        Assert.Equal(2, cache.RigRebuildCount);
        Assert.Same(bodyBrushRef, cache.BodyBrush);
        Assert.NotSame(eyelidBrushRef, cache.EyelidBrush);
        Assert.True(cache.EyelidBrush.IsFrozen);

        // Switching skin rebuilds skin brushes
        Assert.True(cache.EnsureFor(skinB, rigV2));
        Assert.Equal(2, cache.SkinRebuildCount);
        Assert.NotSame(bodyBrushRef, cache.BodyBrush);
        Assert.True(cache.BodyBrush.IsFrozen);
    }

    [Fact]
    public void Slingshot_power_buckets_and_color_brushes_are_frozen_and_reused_across_frames()
    {
        var cache = new FrozenRenderPaletteCache();

        SlingshotPowerVisuals lowPowerFirst = cache.GetSlingshotPowerVisuals(0.2);
        SlingshotPowerVisuals lowPowerSecond = cache.GetSlingshotPowerVisuals(0.2);
        SlingshotPowerVisuals highPower = cache.GetSlingshotPowerVisuals(0.95);

        Assert.Same(lowPowerFirst, lowPowerSecond);
        Assert.NotSame(lowPowerFirst, highPower);
        Assert.True(lowPowerFirst.DotBrush.IsFrozen);
        Assert.True(lowPowerFirst.RingPen.IsFrozen);
        Assert.True(lowPowerFirst.BackBandPen.IsFrozen);
        Assert.True(lowPowerFirst.FrontBandPen.IsFrozen);
        Assert.True(cache.HitTargetBrush.IsFrozen);
        Assert.True(cache.HitTargetRingPen.IsFrozen);
        Assert.True(cache.DefaultPillBackgroundBrush.IsFrozen);
        Assert.True(cache.PillBorderPen.IsFrozen);

        var pink = System.Windows.Media.Color.FromRgb(255, 143, 163);
        var pinkFirst = cache.GetFrozenBrush(pink);
        var pinkSecond = cache.GetFrozenBrush(pink);
        Assert.Same(pinkFirst, pinkSecond);
        Assert.True(pinkFirst.IsFrozen);
    }

    [Fact]
    public void Character_pack_manager_populates_frozen_walk_sheet_frames_from_anim_json()
    {
        string packDir = Path.Combine(_tempRoot, "walker");
        TestPngFactory.WriteSolidPng(Path.Combine(packDir, "main_idle.png"), 64, 64);
        TestPngFactory.WriteSolidPng(Path.Combine(packDir, "walk_sheet.png"), 600, 100);
        File.WriteAllText(
            Path.Combine(packDir, "anim.json"),
            CharacterPackJsonSerializer.SerializeAnimation(new CharacterAnimationConfig
            {
                CharacterId = "walker",
                DisplayName = "Walker Cat",
                WalkSheet = new WalkSheetConfig
                {
                    File = "walk_sheet.png",
                    FrameCount = 6,
                    Fps = 12,
                    FrameWidth = 100,
                    FrameHeight = 100,
                    EyeTrackingInWalk = true,
                    FrameEyes = new[]
                    {
                        new WalkFrameEyeSocket { LeftX = 0.6, LeftY = 0.4, RightX = 0.75, RightY = 0.4, Rx = 0.05, Ry = 0.06 }
                    }
                }
            }));

        using var manager = new CharacterPackManager(_tempRoot);
        CharacterSpritePack? pack = manager.GetPack("walker");

        Assert.NotNull(pack);
        Assert.Equal(6, pack.WalkSheetFrames.Count);
        Assert.All(pack.WalkSheetFrames, frame =>
        {
            Assert.Equal(100, frame.PixelWidth);
            Assert.Equal(100, frame.PixelHeight);
            Assert.True(frame.IsFrozen);
        });
    }

    private static BitmapSource LoadBitmap(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        using var stream = new MemoryStream(bytes, writable: false);
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.StreamSource = stream;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }
}
