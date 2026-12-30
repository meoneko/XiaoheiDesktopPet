using System;
using System.IO;
using System.Threading;
using SkiaSharp;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Headless tests for Ticket 09: Studio CLI startup argument parsing, character pack loading
/// into workspace, and end-to-end Studio export triggering Runtime debounced hot-reload.
/// </summary>
public sealed class StudioStartupAndPackLoaderTests : IDisposable
{
    private readonly string _tempRoot;

    public StudioStartupAndPackLoaderTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "xiaohei-ticket09-" + Guid.NewGuid().ToString("N"));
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
    public void Startup_argument_parser_supports_flag_equals_and_positional_character_directory()
    {
        var flagResult = StudioStartupArgumentParser.Parse(new[] { "--character-dir", @"C:\Pets\xiaohei" });
        Assert.Equal(@"C:\Pets\xiaohei", flagResult.CharacterDirectory);

        var equalsResult = StudioStartupArgumentParser.Parse(new[] { "--character-dir=C:\\Pets\\calico" });
        Assert.Equal(@"C:\Pets\calico", equalsResult.CharacterDirectory);

        var positionalResult = StudioStartupArgumentParser.Parse(new[] { @"C:\Pets\ginger" });
        Assert.Equal(@"C:\Pets\ginger", positionalResult.CharacterDirectory);
        Assert.Null(positionalResult.ProjectDirectory);

        var projectFlagResult = StudioStartupArgumentParser.Parse(new[] { "--project", @"C:\Projects\calico" });
        Assert.Equal(@"C:\Projects\calico", projectFlagResult.ProjectDirectory);
        Assert.Null(projectFlagResult.CharacterDirectory);

        var projectEqualsResult = StudioStartupArgumentParser.Parse(new[] { "--project=C:\\Projects\\xiaohei" });
        Assert.Equal(@"C:\Projects\xiaohei", projectEqualsResult.ProjectDirectory);

        string studioProjectDir = Path.Combine(_tempRoot, "calico-project");
        Directory.CreateDirectory(studioProjectDir);
        File.WriteAllText(Path.Combine(studioProjectDir, StudioProjectManifest.ManifestFileName), "{}");
        var positionalProjectResult = StudioStartupArgumentParser.Parse(new[] { studioProjectDir });
        Assert.Equal(studioProjectDir, positionalProjectResult.ProjectDirectory);
        Assert.Null(positionalProjectResult.CharacterDirectory);

        var emptyResult = StudioStartupArgumentParser.Parse(Array.Empty<string>());
        Assert.Null(emptyResult.CharacterDirectory);
        Assert.Null(emptyResult.ProjectDirectory);
    }

    [Fact]
    public void Pack_loader_loads_rig_anim_and_part_sprites_into_workspace()
    {
        var cleanup = new ImageCleanupService();
        var exporter = new AtomicPackExporter(cleanup);
        using var exportWorkspace = new StudioWorkspaceService(cleanup, exporter);

        string sourcePng = Path.Combine(_tempRoot, "raw_cat.png");
        WriteSyntheticCharacterPng(sourcePng, 128, 128);

        exportWorkspace.LoadRawImage(sourcePng);
        exportWorkspace.RigConfig = new CharacterRigConfig
        {
            MainLeftEyeX = 0.28,
            NeckPivotY = 0.58,
            EyelidColorHex = "#332211"
        };
        exportWorkspace.ExportPack("xiaohei", "Tiểu Hắc (Ghibli)", _tempRoot, "#221122");

        string packDir = Path.Combine(_tempRoot, "xiaohei");
        using var loadedWorkspace = new StudioWorkspaceService(cleanup, exporter);
        var loader = new CharacterPackLoaderService();

        LoadedCharacterPackInfo info = loader.LoadIntoWorkspace(packDir, loadedWorkspace);

        Assert.Equal("xiaohei", info.CharacterId);
        Assert.Equal("Tiểu Hắc (Ghibli)", info.DisplayName);
        Assert.Equal("#221122", info.BadgeColorHex);
        Assert.Equal(_tempRoot, info.OutputRootDirectory);
        Assert.True(info.LoadedPartCount > 0);
        Assert.Equal(0.28, loadedWorkspace.RigConfig.MainLeftEyeX, precision: 4);
        Assert.Equal(0.58, loadedWorkspace.RigConfig.NeckPivotY, precision: 4);
        Assert.Equal("#332211", loadedWorkspace.RigConfig.EyelidColorHex);
        Assert.NotEmpty(loadedWorkspace.GetPartOverrides());
    }

    [Fact]
    public void End_to_end_studio_atomic_export_triggers_runtime_debounced_hot_reload()
    {
        var cleanup = new ImageCleanupService();
        var exporter = new AtomicPackExporter(cleanup);
        using var studioWorkspace = new StudioWorkspaceService(cleanup, exporter);

        string sourcePng = Path.Combine(_tempRoot, "cat_v1.png");
        WriteSyntheticCharacterPng(sourcePng, 128, 128);

        studioWorkspace.LoadRawImage(sourcePng);
        studioWorkspace.RigConfig = new CharacterRigConfig { MainLeftEyeX = 0.24 };
        studioWorkspace.ExportPack("xiaohei", "Tiểu Hắc V1", _tempRoot, "#1E1D23");

        using var runtimeManager = new CharacterPackManager(
            _tempRoot,
            debounceDelay: TimeSpan.FromMilliseconds(80));

        CharacterSpritePack? initialPack = runtimeManager.GetPack("xiaohei");
        Assert.NotNull(initialPack);
        Assert.Equal(0.24, initialPack.Rig.MainLeftEyeX, precision: 4);
        Assert.Equal("Tiểu Hắc V1", initialPack.Animation?.DisplayName);

        using var reloadedSignal = new ManualResetEventSlim(false);
        CharacterSpritePack? reloadedPack = null;
        runtimeManager.ActivePackReloaded += (_, args) =>
        {
            if (string.Equals(args.CharacterId, "xiaohei", StringComparison.OrdinalIgnoreCase)
                && (args.Pack?.Animation?.DisplayName == "Tiểu Hắc V2"))
            {
                reloadedPack = args.Pack;
                reloadedSignal.Set();
            }
        };

        runtimeManager.StartWatching();

        // Simulate clicking Export in XiaoheiPetStudio with updated rig + displayName
        studioWorkspace.RigConfig = new CharacterRigConfig { MainLeftEyeX = 0.33 };
        studioWorkspace.ExportPack("xiaohei", "Tiểu Hắc V2", _tempRoot, "#1E1D23");

        Assert.True(reloadedSignal.Wait(TimeSpan.FromSeconds(5)));
        Assert.NotNull(reloadedPack);
        Assert.Equal(0.33, reloadedPack.Rig.MainLeftEyeX, precision: 4);
        Assert.Equal("Tiểu Hắc V2", reloadedPack.Animation?.DisplayName);
        Assert.Equal(1, runtimeManager.ResidentPackCount);
    }

    private static void WriteSyntheticCharacterPng(string path, int width, int height)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            using var paint = new SKPaint { Color = new SKColor(35, 32, 42, 255), IsAntialias = true };
            canvas.DrawCircle(width / 2f, height / 2f, width * 0.32f, paint);
        }

        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream stream = File.Create(path);
        data.SaveTo(stream);
    }
}
