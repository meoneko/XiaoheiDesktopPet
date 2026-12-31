using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

public sealed class PackExportSafetyTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("xiaohei-export-").FullName;
    private readonly string _packs;
    private readonly string _pack;
    private readonly string _cat;
    private readonly string _tail;

    public PackExportSafetyTests()
    {
        _packs = Path.Combine(_folder, "packs");
        _pack = Path.Combine(_packs, "cat");
        _cat = DrawPicture("cat.png", body: true);
        _tail = DrawPicture("tail.png", body: false);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void An_export_without_split_removes_the_old_layers_and_nothing_else()
    {
        Export(isSplit: true);
        string[] others = { "main_sleep.png", "mini_idle.png", "main_walk_1.png", "notes.txt" };
        foreach (string other in others)
        {
            File.WriteAllText(Path.Combine(_pack, other), other);
        }

        Export(isSplit: false);

        string[] expected = others.Concat(new[] { "main_idle.png", "rig.json", "anim.json" }).Order().ToArray();
        Assert.Equal(expected, Directory.GetFiles(_pack).Select(Path.GetFileName).Order());
    }

    [Fact]
    public void An_export_that_fails_halfway_leaves_the_pack_as_it_was()
    {
        Export(isSplit: true);
        string[] files = Directory.GetFiles(_pack);
        byte[][] before = files.Select(File.ReadAllBytes).ToArray();
        using (File.Open(Path.Combine(_pack, "rig.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.ThrowsAny<Exception>(() => Export(isSplit: false, fur: SKColors.Orange));
        }

        Assert.Equal(files, Directory.GetFiles(_pack));
        Assert.Equal(before, files.Select(File.ReadAllBytes));
        Assert.Equal(new[] { _pack }, Directory.GetDirectories(_packs));
    }

    // As a virus scanner does with a picture that was just written.
    [Fact]
    public async Task An_export_waits_for_a_program_that_is_only_reading_a_file()
    {
        Export(isSplit: true);
        string picture = Path.Combine(_pack, "main_idle.png");
        byte[] before = File.ReadAllBytes(picture);
        FileStream reader = File.Open(picture, FileMode.Open, FileAccess.Read, FileShare.Read);
        Task reading = Task.Delay(TimeSpan.FromMilliseconds(200)).ContinueWith(_ => reader.Dispose());

        Export(isSplit: true, fur: SKColors.Orange);

        await reading;
        Assert.NotEqual(before, File.ReadAllBytes(picture));
    }

    [Fact]
    public void An_export_of_a_single_layer_keeps_the_other_layers()
    {
        Export(isSplit: true);
        string[] files = Directory.GetFiles(_pack);

        using StudioWorkspaceService workspace = NewWorkspace();
        workspace.SetPartOverride(CharacterPartKind.MainTail, _tail, requiresBackgroundRemoval: false);
        workspace.ExportPack("cat", "Mèo", _packs);

        Assert.Equal(files, Directory.GetFiles(_pack));
    }

    [Fact]
    public void A_layer_that_reaches_out_of_the_character_is_kept_whole()
    {
        using StudioWorkspaceService workspace = NewWorkspace();
        workspace.LoadRawImage(_tail);
        workspace.SetPartOverride(CharacterPartKind.MainBody, _cat, requiresBackgroundRemoval: false);

        using SKBitmap? body = workspace.CreatePartPreview(CharacterPartKind.MainBody);

        Assert.True(body!.Width >= 200);
        Assert.True(body.Height >= 200);
    }

    // Both pictures come from one drawing with margins, so the tail belongs where the drawing has it.
    [Fact]
    public void A_layer_drawn_on_the_canvas_of_the_character_stays_in_its_place()
    {
        Export(isSplit: true);
        SKRectI expected = FindOpaque(Path.Combine(_pack, "main_tail.png"), out SKSizeI canvas);

        using StudioWorkspaceService workspace = NewWorkspace();
        workspace.LoadRawImage(_cat);
        workspace.SetPartOverride(CharacterPartKind.MainTail, _tail, requiresBackgroundRemoval: false);
        workspace.ExportPack("cat", "Mèo", _packs);

        SKRectI tail = FindOpaque(Path.Combine(_pack, "main_tail.png"), out SKSizeI exported);
        Assert.Equal(canvas, exported);
        Assert.Equal((150, 110), (tail.Left, tail.Top));
        Assert.Equal(expected.Right, tail.Right);
        using SKBitmap? preview = workspace.CreatePartPreview(CharacterPartKind.MainTail);
        Assert.Equal(canvas, new SKSizeI(preview!.Width, preview.Height));
    }

    [Theory]
    [InlineData("../sources")]
    [InlineData("..")]
    [InlineData("other")]
    public void A_run_is_known_by_its_folder_and_not_by_the_name_inside_it(string name)
    {
        string kept = Path.Combine(_folder, "sources", "raw.png");
        Directory.CreateDirectory(Path.GetDirectoryName(kept)!);
        File.WriteAllText(kept, "raw");
        string run = Path.Combine(_folder, StudioRunHistoryStore.RunsFolderName, "run-1");
        Directory.CreateDirectory(run);
        File.WriteAllText(Path.Combine(run, RunArtifactManifest.FileName), $$"""{"runId":"{{name}}"}""");
        var history = new StudioRunHistoryStore();

        Assert.Equal("run-1", Assert.Single(history.ListRuns(_folder)).RunId);
        Assert.Equal(1, history.PruneRuns(_folder, maxUnpinnedRuns: 0));

        Assert.True(File.Exists(kept));
        Assert.False(Directory.Exists(run));
    }

    [Theory]
    [InlineData("../sources")]
    [InlineData("..")]
    public void A_run_cannot_be_recorded_outside_its_folder(string name)
    {
        var run = new RunArtifactManifest { RunId = name };

        Assert.Throws<ArgumentException>(() => new StudioRunHistoryStore().RecordRun(_folder, run));
    }

    [Fact]
    public void A_new_character_picture_keeps_the_pins_set_on_the_walk_picture()
    {
        using StudioWorkspaceService workspace = NewWorkspace();
        workspace.LoadWalkSourceImage(_cat);
        var pins = new WalkBoneRig { Head = new WalkNormalizedPoint(0.123, 0.2) };
        workspace.WalkSettings = workspace.WalkSettings.WithBoneRig(pins) with { FrameCount = 14 };

        workspace.LoadRawImage(_cat);

        Assert.Equal(pins.Head, workspace.WalkSettings.BoneRig.Head);
        Assert.Equal(14, workspace.WalkSettings.FrameCount);
    }

    private void Export(bool isSplit, SKColor? fur = null)
    {
        using StudioWorkspaceService workspace = NewWorkspace();
        workspace.LoadRawImage(fur == null ? _cat : DrawPicture("other.png", body: true, fur));
        workspace.EnableAutoSplit = isSplit;
        workspace.ExportPack("cat", "Mèo", _packs);
    }

    private static StudioWorkspaceService NewWorkspace()
    {
        var cleanup = new ImageCleanupService();
        return new StudioWorkspaceService(cleanup, new AtomicPackExporter(cleanup));
    }

    // The character fills 40..240 by 40..240 of a canvas of 300 by 300.
    private string DrawPicture(string name, bool body, SKColor? fur = null)
    {
        using var bitmap = new SKBitmap(300, 300, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            using var paint = new SKPaint { Color = fur ?? SKColors.Black };
            if (body)
            {
                canvas.DrawRect(SKRect.Create(40, 40, 150, 200), paint);
            }

            canvas.DrawRect(SKRect.Create(190, 150, 50, 20), paint);
        }

        string path = Path.Combine(_folder, name);
        using FileStream stream = File.Create(path);
        bitmap.Encode(stream, SKEncodedImageFormat.Png, 100);
        return path;
    }

    private static SKRectI FindOpaque(string path, out SKSizeI canvas)
    {
        using SKBitmap bitmap = SKBitmap.Decode(path);
        canvas = new SKSizeI(bitmap.Width, bitmap.Height);
        SKColor[] pixels = bitmap.Pixels;
        SKRectI found = SKRectI.Empty;
        for (int index = 0; index < pixels.Length; index++)
        {
            if (pixels[index].Alpha > 128)
            {
                SKRectI pixel = SKRectI.Create(index % bitmap.Width, index / bitmap.Width, 1, 1);
                found = found.IsEmpty ? pixel : SKRectI.Union(found, pixel);
            }
        }

        return found;
    }
}
