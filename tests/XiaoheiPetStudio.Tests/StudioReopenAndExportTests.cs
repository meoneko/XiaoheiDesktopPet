using System;
using System.IO;
using System.Linq;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

public sealed class StudioReopenAndExportTests : IDisposable
{
    private static readonly SKColor DarkFur = new(30, 29, 35);
    private static readonly CharacterPartKind[] BodyLayers =
    {
        CharacterPartKind.MainBody, CharacterPartKind.MainHead, CharacterPartKind.MainHeadCore,
        CharacterPartKind.MainEarLeft, CharacterPartKind.MainEarRight, CharacterPartKind.MainTail
    };

    private readonly string _folder = Directory.CreateTempSubdirectory("xiaohei-reopen-").FullName;
    private readonly string _packs;
    private readonly string _cat;

    public StudioReopenAndExportTests()
    {
        _packs = Path.Combine(_folder, "packs");
        _cat = Path.Combine(_folder, "cat.png");
        using SKBitmap bitmap = DrawCat(SKColors.White);
        Save(bitmap, _cat);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Exporting_a_reopened_split_pack_keeps_its_layers_in_place()
    {
        ExportNewPack("cat", isSplit: true);
        byte[][] before = ReadBodyLayerShapes("cat");

        using StudioWorkspaceService workspace = NewWorkspace();
        new CharacterPackLoaderService().LoadIntoWorkspace(PackFolder("cat"), workspace);
        workspace.ExportPack("cat", "Mèo", _packs);

        Assert.Equal(before, ReadBodyLayerShapes("cat"));
    }

    [Fact]
    public void An_imported_layer_is_previewed_on_its_full_canvas()
    {
        using StudioWorkspaceService workspace = NewWorkspace();
        workspace.SetPartOverride(CharacterPartKind.MainTail, _cat, requiresBackgroundRemoval: true);
        workspace.SetPartOverride(CharacterPartKind.MainSleep, _cat, requiresBackgroundRemoval: true);

        using SKBitmap? tail = workspace.CreatePartPreview(CharacterPartKind.MainTail);
        using SKBitmap? sleep = workspace.CreatePartPreview(CharacterPartKind.MainSleep);

        Assert.Equal((200, 200), (tail!.Width, tail.Height));
        Assert.True(sleep!.Width < 200);
    }

    [Fact]
    public void A_trimmed_transparent_character_is_not_taken_for_background()
    {
        using SKBitmap whole = DrawCat(SKColors.Transparent);
        using var trimmed = new SKBitmap();
        whole.ExtractSubset(trimmed, new SKRectI(40, 15, 190, 190));

        using SKBitmap cleaned = new ImageCleanupService().Process(trimmed);

        Assert.Equal(CountOpaque(trimmed), CountOpaque(cleaned));
    }

    [Fact]
    public void A_project_that_fails_to_open_leaves_the_open_one_untouched()
    {
        var projects = new StudioProjectService();
        string open = Path.Combine(_folder, "open");
        string damaged = Path.Combine(_folder, "damaged");
        using StudioWorkspaceService workspace = NewWorkspace();
        workspace.LoadRawImage(_cat);
        projects.SaveProject(damaged, workspace, "damaged", "Hỏng");
        workspace.RigConfig = new CharacterRigConfig { NeckPivotX = 0.41 };
        projects.SaveProject(open, workspace, "open", "Đang mở");
        File.WriteAllText(
            Path.Combine(damaged, StudioProjectService.SourcesFolderName, StudioProjectService.RawSourceFileName),
            "not a picture");
        StudioWorkSnapshot before = TakeSnapshot(workspace);

        Assert.Throws<InvalidDataException>(() => projects.OpenProject(damaged, workspace));

        Assert.True(TakeSnapshot(workspace).IsSameWorkAs(before));
        Assert.NotNull(projects.SaveProject(open, workspace, "open", "Đang mở").RawSourceRelativePath);
    }

    [Fact]
    public void Opening_a_pack_leaves_nothing_of_the_character_before_it()
    {
        ExportNewPack("split", isSplit: true);
        ExportNewPack("plain", isSplit: false);
        string[] before = Directory.GetFiles(PackFolder("plain"));

        using StudioWorkspaceService workspace = NewWorkspace();
        workspace.LoadRawImage(_cat);
        workspace.LoadWalkSourceImage(_cat);
        workspace.SetBakedWalkSheet(new WalkBakeResult(new SKBitmap(8, 8), new WalkSheetConfig { File = "walk_sheet.png" }));
        var loader = new CharacterPackLoaderService();
        loader.LoadIntoWorkspace(PackFolder("split"), workspace);
        loader.LoadIntoWorkspace(PackFolder("plain"), workspace);
        workspace.ExportPack("plain", "Mèo", _packs);

        Assert.Equal(before, Directory.GetFiles(PackFolder("plain")));
        Assert.Null(workspace.RawSourceBitmap);
        Assert.Null(workspace.WalkSourceBitmap);
        Assert.Null(workspace.BakedWalkSheet);
    }

    [Fact]
    public void Opening_a_pack_does_not_shrink_it_to_the_size_of_the_project_before_it()
    {
        ExportNewPack("cat", isSplit: false);
        using StudioWorkspaceService workspace = NewWorkspace();
        workspace.RefreshPreview(new ImageCleanupOptions { TargetMaxWidth = 60, TargetMaxHeight = 60 });

        new CharacterPackLoaderService().LoadIntoWorkspace(PackFolder("cat"), workspace);
        workspace.ExportPack("cat", "Mèo", _packs);

        using SKBitmap idle = SKBitmap.Decode(Path.Combine(PackFolder("cat"), "main_idle.png"));
        Assert.Equal((150, 175), (idle.Width, idle.Height));
    }

    // Drawing a disposed picture ends the process, so the test only looks at who owns it.
    [Fact]
    public void The_live_preview_keeps_its_picture_when_the_workspace_makes_a_new_one()
    {
        using StudioWorkspaceService workspace = NewWorkspace();
        workspace.LoadRawImage(_cat);
        using LivePreviewAssetBundle bundle = new LivePreviewAssetBuilder().Build(workspace);

        workspace.RefreshPreview(new ImageCleanupOptions());

        Assert.NotEqual(IntPtr.Zero, bundle.Assets.IdleFallback!.Handle);
    }

    private static StudioWorkspaceService NewWorkspace()
    {
        var cleanup = new ImageCleanupService();
        return new StudioWorkspaceService(cleanup, new AtomicPackExporter(cleanup));
    }

    private static StudioWorkSnapshot TakeSnapshot(StudioWorkspaceService workspace)
        => new(workspace, workspace.CleanupOptions, workspace.WalkSettings, "open", "Đang mở");

    private void ExportNewPack(string id, bool isSplit)
    {
        using StudioWorkspaceService workspace = NewWorkspace();
        workspace.LoadRawImage(_cat);
        workspace.EnableAutoSplit = isSplit;
        workspace.ExportPack(id, "Mèo", _packs);
    }

    private string PackFolder(string id) => Path.Combine(_packs, id);

    private byte[][] ReadBodyLayerShapes(string id) => BodyLayers.Select(kind =>
    {
        using SKBitmap layer = SKBitmap.Decode(Path.Combine(PackFolder(id), CharacterPartCatalog.GetFileName(kind)));
        return layer.Pixels.Select(pixel => pixel.Alpha).ToArray();
    }).ToArray();

    private static int CountOpaque(SKBitmap bitmap) => bitmap.Pixels.Count(pixel => pixel.Alpha > 128);

    private static SKBitmap DrawCat(SKColor background)
    {
        var bitmap = new SKBitmap(200, 200, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(background);
        using var fur = new SKPaint { Color = DarkFur, IsAntialias = true };
        canvas.DrawOval(100, 60, 60, 45, fur);
        canvas.DrawOval(100, 140, 40, 50, fur);
        canvas.DrawRect(130, 150, 60, 12, fur);
        return bitmap;
    }

    private static void Save(SKBitmap bitmap, string path)
    {
        using FileStream stream = File.Create(path);
        bitmap.Encode(stream, SKEncodedImageFormat.Png, 100);
    }
}
