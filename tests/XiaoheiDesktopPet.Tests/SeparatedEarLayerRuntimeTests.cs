using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using XiaoheiDesktopPet.Contracts;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class SeparatedEarLayerRuntimeTests : IDisposable
{
    private readonly string _tempRoot;

    public SeparatedEarLayerRuntimeTests()
    {
        _tempRoot = Path.Combine(
            Path.GetTempPath(),
            "XiaoheiSeparatedEarsTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    [Fact]
    public void Pack_manager_loads_separated_ear_layers_and_pet_renderer_falls_back_gracefully_on_legacy_pack()
    {
        string separatedDir = Path.Combine(_tempRoot, "separated");
        Directory.CreateDirectory(separatedDir);
        WriteTestPng(Path.Combine(separatedDir, "main_body.png"));
        WriteTestPng(Path.Combine(separatedDir, "main_head_core.png"));
        WriteTestPng(Path.Combine(separatedDir, "main_ear_l.png"));
        WriteTestPng(Path.Combine(separatedDir, "main_ear_r.png"));
        File.WriteAllText(
            Path.Combine(separatedDir, "anim.json"),
            CharacterPackJsonSerializer.SerializeAnimation(new CharacterAnimationConfig
            {
                CharacterId = "separated",
                DisplayName = "Separated"
            }));

        string legacyDir = Path.Combine(_tempRoot, "legacy");
        Directory.CreateDirectory(legacyDir);
        WriteTestPng(Path.Combine(legacyDir, "main_body.png"));
        WriteTestPng(Path.Combine(legacyDir, "main_head.png"));
        File.WriteAllText(
            Path.Combine(legacyDir, "anim.json"),
            CharacterPackJsonSerializer.SerializeAnimation(new CharacterAnimationConfig
            {
                CharacterId = "legacy",
                DisplayName = "Legacy"
            }));

        using var manager = new CharacterPackManager(_tempRoot);
        CharacterSpritePack? separatedPack = manager.GetPack("separated");
        Assert.NotNull(separatedPack);
        Assert.True(separatedPack.HasMainPuppet);
        Assert.True(separatedPack.HasSeparatedEars);

        CharacterSpritePack? legacyPack = manager.GetPack("legacy");
        Assert.NotNull(legacyPack);
        Assert.True(legacyPack.HasMainPuppet);
        Assert.False(legacyPack.HasSeparatedEars);

        // Verify MainPuppetLayerRenderer draws both separated-ear and legacy packs headlessly without error.
        var palette = new FrozenRenderPaletteCache();
        var skin = PetSkin.BuiltInSkins[0];
        palette.EnsureFor(skin, separatedPack.Rig);
        var pet = new PetEntity
        {
            Id = 1,
            Kind = PetKind.MainCat,
            BaseRadius = 42.0,
            State = PetState.Idle
        };
        var pose = new PetRigPose();

        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            MainPuppetLayerRenderer.DrawMainPuppet(dc, pet, pose, separatedPack, palette, flipX: false);
            palette.EnsureFor(skin, legacyPack.Rig);
            MainPuppetLayerRenderer.DrawMainPuppet(dc, pet, pose, legacyPack, palette, flipX: true);
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static void WriteTestPng(string path)
    {
        var bitmap = BitmapSource.Create(
            32,
            32,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            new byte[32 * 32 * 4],
            32 * 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using FileStream fs = File.Create(path);
        encoder.Save(fs);
    }
}
