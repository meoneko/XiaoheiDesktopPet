using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Headless tests for Studio Project persistence, source artwork round-tripping,
/// runtime-root separation, and automatic <c>runs/</c> retention pruning.
/// </summary>
public sealed class StudioProjectServiceTests : IDisposable
{
    private readonly string _tempRoot;

    public StudioProjectServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "xiaohei-project-tests-" + Guid.NewGuid().ToString("N"));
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
    public void Saving_and_reopening_studio_project_roundtrips_artwork_and_all_settings()
    {
        var cleanup = new ImageCleanupService();
        var exporter = new AtomicPackExporter(cleanup);
        using var saveWorkspace = new StudioWorkspaceService(cleanup, exporter);

        string rawPng = Path.Combine(_tempRoot, "raw_calico.png");
        string tailPng = Path.Combine(_tempRoot, "tail_override.png");
        string walkPng = Path.Combine(_tempRoot, "walk_side.png");
        WriteSyntheticPng(rawPng, 160, 160, new SKColor(230, 140, 80, 255));
        WriteSyntheticPng(tailPng, 96, 96, new SKColor(60, 50, 40, 255));
        WriteSyntheticPng(walkPng, 200, 160, new SKColor(210, 120, 70, 255));

        saveWorkspace.LoadRawImage(rawPng);
        saveWorkspace.RefreshPreview(new ImageCleanupOptions
        {
            BackgroundColorTolerance = 28,
            AntiHaloPasses = 3,
            AntiHaloColorTolerance = 60,
            TargetMaxWidth = 280,
            TargetMaxHeight = 280
        });
        saveWorkspace.SetPartOverride(CharacterPartKind.MainTail, tailPng, requiresBackgroundRemoval: false);
        saveWorkspace.LoadWalkSourceImage(walkPng);
        saveWorkspace.EnableAutoSplit = true;
        saveWorkspace.SplitBounds = new PartSplitBounds
        {
            EarBottomY = 0.25,
            HeadBottomY = 0.54,
            LeftEarRightX = 0.40,
            RightEarLeftX = 0.61,
            TailSplitX = 0.74
        };
        saveWorkspace.RigConfig = new CharacterRigConfig
        {
            MainLeftEyeX = 0.27,
            MainRightEyeX = 0.63,
            NeckPivotY = 0.57,
            EyelidColorHex = "#332211"
        };
        saveWorkspace.WalkSettings = new WalkProjectSettings
        {
            BakeMode = WalkBakeMode.MeshBone,
            BoneRig = new WalkBoneRig
            {
                FrontLeftLeg = new WalkNormalizedPoint(0.70, 0.88),
                Tail = new WalkNormalizedPoint(0.11, 0.52)
            },
            EyeSockets = new WalkEyeSocketSpec
            {
                LeftX = 0.67,
                LeftY = 0.33,
                RightX = 0.81,
                RightY = 0.33
            },
            EyeTrackingInWalk = true,
            RequiresBackgroundRemoval = false,
            FrameCount = 12,
            Fps = 14,
            FrameWidth = 240,
            FrameHeight = 190,
            GridColumns = 4,
            GridRows = 2,
            OptimizationStylePreset = "soft-ghibli-stroll",
            OptimizationSeed = 42,
            GaitParameters = new Dictionary<string, double>
            {
                ["dutyFactor"] = 0.62,
                ["strideAmplitude"] = 0.14
            },
            OptimizationObjectiveWeights = new Dictionary<string, double>
            {
                ["footSlide"] = 1.0,
                ["fidelityPenalty"] = 0.45
            }
        };

        DateTimeOffset fixedCreated = new(2026, 12, 24, 5, 0, 0, TimeSpan.Zero);
        DateTimeOffset currentTime = fixedCreated;
        var projectService = new StudioProjectService(() => currentTime);

        string projectDir = Path.Combine(_tempRoot, "StudioProjects", "calico-pet");
        StudioProjectManifest saved = projectService.SaveProject(
            projectDir,
            saveWorkspace,
            "calico-pet",
            "Mèo Tam Thể",
            "#AA5522");

        Assert.Equal(fixedCreated, saved.CreatedUtc);
        Assert.True(StudioProjectService.IsStudioProjectDirectory(projectDir));
        Assert.True(File.Exists(Path.Combine(projectDir, "sources", StudioProjectService.RawSourceFileName)));
        Assert.True(File.Exists(Path.Combine(projectDir, "sources", StudioProjectService.WalkSourceFileName)));

        // Delete original external files to prove the project is self-contained.
        File.Delete(rawPng);
        File.Delete(tailPng);
        File.Delete(walkPng);

        using var openWorkspace = new StudioWorkspaceService(cleanup, exporter);
        StudioProjectOpenResult opened = projectService.OpenProject(projectDir, openWorkspace);

        Assert.Equal("calico-pet", opened.Manifest.CharacterId);
        Assert.Equal("Mèo Tam Thể", opened.Manifest.DisplayName);
        Assert.Equal("#AA5522", opened.Manifest.BadgeColorHex);
        Assert.True(opened.HasRawSource);
        Assert.True(opened.HasWalkSource);
        Assert.Equal(1, opened.LoadedPartOverrideCount);

        Assert.NotNull(openWorkspace.RawSourceBitmap);
        Assert.NotNull(openWorkspace.CleanedPreviewBitmap);
        Assert.NotNull(openWorkspace.WalkSourceBitmap);
        Assert.Equal(28, openWorkspace.CleanupOptions.BackgroundColorTolerance);
        Assert.Equal(3, openWorkspace.CleanupOptions.AntiHaloPasses);
        Assert.Equal(280, openWorkspace.CleanupOptions.TargetMaxWidth);
        Assert.Equal(0.25, openWorkspace.SplitBounds.EarBottomY, precision: 4);
        Assert.Equal(0.74, openWorkspace.SplitBounds.TailSplitX, precision: 4);
        Assert.Equal(0.27, openWorkspace.RigConfig.MainLeftEyeX, precision: 4);
        Assert.Equal("#332211", openWorkspace.RigConfig.EyelidColorHex);

        Assert.Equal(WalkBakeMode.MeshBone, openWorkspace.WalkSettings.BakeMode);
        Assert.Equal(0.70, openWorkspace.WalkSettings.BoneRig.FrontLeftLeg.X, precision: 4);
        Assert.Equal(0.67, openWorkspace.WalkSettings.EyeSockets.LeftX, precision: 4);
        Assert.True(openWorkspace.WalkSettings.EyeTrackingInWalk);
        Assert.False(openWorkspace.WalkSettings.RequiresBackgroundRemoval);
        Assert.Equal(12, openWorkspace.WalkSettings.FrameCount);
        Assert.Equal(14, openWorkspace.WalkSettings.Fps);
        Assert.Equal(240, openWorkspace.WalkSettings.FrameWidth);
        Assert.Equal("soft-ghibli-stroll", openWorkspace.WalkSettings.OptimizationStylePreset);
        Assert.Equal(42, openWorkspace.WalkSettings.OptimizationSeed);
        Assert.Equal(0.62, openWorkspace.WalkSettings.GaitParameters["dutyFactor"], precision: 4);
        Assert.Equal(0.45, openWorkspace.WalkSettings.OptimizationObjectiveWeights["fidelityPenalty"], precision: 4);

        // Re-saving an already opened project preserves CreatedUtc, original filenames, and updates UpdatedUtc.
        currentTime = fixedCreated.AddMinutes(10);
        StudioProjectManifest resaved = projectService.SaveProject(
            projectDir,
            openWorkspace,
            "calico-pet",
            "Mèo Tam Thể V2");
        Assert.Equal(fixedCreated, resaved.CreatedUtc);
        Assert.Equal(fixedCreated.AddMinutes(10), resaved.UpdatedUtc);
        Assert.Equal("raw_calico.png", resaved.RawSourceOriginalFileName);
        Assert.Single(resaved.PartOverrides);
        Assert.Equal("tail_override.png", resaved.PartOverrides[0].OriginalFileName);
    }

    [Fact]
    public void Saving_project_inside_runtime_characters_root_is_rejected()
    {
        var cleanup = new ImageCleanupService();
        var exporter = new AtomicPackExporter(cleanup);
        using var workspace = new StudioWorkspaceService(cleanup, exporter);
        var projectService = new StudioProjectService();

        string charactersRoot = Path.Combine(_tempRoot, "Assets", "Characters");
        Directory.CreateDirectory(charactersRoot);
        string invalidProjectDir = Path.Combine(charactersRoot, "calico-project");

        Assert.Throws<InvalidOperationException>(() =>
            projectService.SaveProject(
                invalidProjectDir,
                workspace,
                "calico",
                "Calico",
                charactersRootDirectory: charactersRoot));

        string defaultProjectsRoot = StudioProjectService.ResolveDefaultProjectsRoot();
        Assert.DoesNotContain("Assets" + Path.DirectorySeparatorChar + "Characters", defaultProjectsRoot);
    }

    [Fact]
    public void Run_retention_prunes_unpinned_runs_beyond_20_while_preserving_pinned_and_exported()
    {
        DateTimeOffset baseTime = new(2026, 12, 24, 1, 0, 0, TimeSpan.Zero);
        var projectService = new StudioProjectService(() => baseTime);
        string projectDir = Path.Combine(_tempRoot, "StudioProjects", "retention-test");
        Directory.CreateDirectory(projectDir);

        // Record 1 pinned run and 1 exported run at the oldest timestamps.
        projectService.RecordRun(projectDir, new RunArtifactManifest
        {
            RunId = "run-pinned-old",
            CreatedUtc = baseTime.AddMinutes(1),
            IsPinned = true
        });
        projectService.RecordRun(projectDir, new RunArtifactManifest
        {
            RunId = "run-exported-old",
            CreatedUtc = baseTime.AddMinutes(2),
            IsExported = true
        });

        // Record 25 unpinned, unexported runs.
        for (int i = 1; i <= 25; i++)
        {
            projectService.RecordRun(projectDir, new RunArtifactManifest
            {
                RunId = $"run-auto-{i:D2}",
                CreatedUtc = baseTime.AddMinutes(10 + i),
                IsPinned = false,
                IsExported = false
            });
        }

        IReadOnlyList<RunArtifactManifest> remaining = projectService.ListRuns(projectDir);

        // 20 latest unpinned + 1 pinned + 1 exported = 22 runs total.
        Assert.Equal(22, remaining.Count);
        Assert.Contains(remaining, r => r.RunId == "run-pinned-old");
        Assert.Contains(remaining, r => r.RunId == "run-exported-old");

        // Oldest 5 unpinned runs (01..05) must be pruned from disk; 06..25 must remain.
        for (int i = 1; i <= 5; i++)
        {
            Assert.False(Directory.Exists(Path.Combine(projectDir, "runs", $"run-auto-{i:D2}")));
        }

        for (int i = 6; i <= 25; i++)
        {
            Assert.True(Directory.Exists(Path.Combine(projectDir, "runs", $"run-auto-{i:D2}")));
        }
    }

    private static void WriteSyntheticPng(string path, int width, int height, SKColor fill)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            using var paint = new SKPaint { Color = fill, IsAntialias = true };
            canvas.DrawCircle(width / 2f, height / 2f, Math.Min(width, height) * 0.32f, paint);
        }

        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream stream = File.Create(path);
        data.SaveTo(stream);
    }
}
