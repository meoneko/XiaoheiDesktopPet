using System;
using System.IO;
using SkiaSharp;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

public sealed class OddSilhouetteTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("xiaohei-odd-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_picture_of_any_size_gets_an_estimate()
    {
        var estimator = new SilhouetteCalibrationEstimator();
        int[] sizes = { 1, 2, 3, 4, 7, 200 };
        foreach (int width in sizes)
        {
            foreach (int height in sizes)
            {
                using var filled = new SKBitmap(width, height);
                filled.Erase(SKColors.Black);
                Assert.NotNull(estimator.EstimateFromFrontCharacter(filled));

                using var corner = new SKBitmap(width, height);
                corner.Erase(SKColors.Transparent);
                corner.SetPixel(width - 1, height - 1, SKColors.Black);
                Assert.NotNull(estimator.EstimateFromFrontCharacter(corner));
            }
        }
    }

    [Fact]
    public void A_walk_without_a_character_is_exported_only_into_a_pack_that_has_one()
    {
        using var character = new SKBitmap(64, 64);
        character.Erase(SKColors.Black);
        using var walk = new SKBitmap(128, 64);
        walk.Erase(SKColors.Black);
        var exporter = new AtomicPackExporter(new ImageCleanupService());
        CharacterPackExportRequest Request(SKBitmap? raw) => new()
        {
            CharacterId = "cat",
            OutputRootDirectory = _folder,
            RawSourceImage = raw,
            WalkSheetBitmap = walk,
            CleanupOptions = new ImageCleanupOptions { SkipBackgroundRemoval = true }
        };

        Assert.Throws<InvalidOperationException>(() => exporter.Export(Request(raw: null)));
        Assert.Empty(Directory.GetFileSystemEntries(_folder));

        exporter.Export(Request(character));
        exporter.Export(Request(raw: null));

        Assert.True(File.Exists(Path.Combine(_folder, "cat", "main_idle.png")));
    }
}
