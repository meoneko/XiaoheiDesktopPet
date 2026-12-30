using System;
using System.IO;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

public sealed class StudioWorkSnapshotTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("xiaohei-snapshot-").FullName;
    private readonly string _picture;
    private readonly StudioWorkspaceService _workspace;

    public StudioWorkSnapshotTests()
    {
        _picture = Path.Combine(_folder, "cat.png");
        using var bitmap = new SKBitmap(64, 64);
        bitmap.Erase(SKColors.OrangeRed);
        using FileStream stream = File.Create(_picture);
        bitmap.Encode(stream, SKEncodedImageFormat.Png, 100);

        var cleanup = new ImageCleanupService();
        _workspace = new StudioWorkspaceService(cleanup, new AtomicPackExporter(cleanup));
    }

    public void Dispose()
    {
        _workspace.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Work_that_was_not_touched_is_the_same()
    {
        _workspace.LoadRawImage(_picture);
        _workspace.SetPartOverride(CharacterPartKind.MainTail, _picture, requiresBackgroundRemoval: false);

        AssertChanges(false, () => { });
    }

    [Fact]
    public void Saving_a_project_does_not_count_as_a_change()
    {
        _workspace.LoadRawImage(_picture);

        AssertChanges(false, () => new StudioProjectService().SaveProject(
            Path.Combine(_folder, "project"), _workspace, "cat", "Mèo"));
    }

    [Fact]
    public void Loading_a_picture_is_a_change_even_when_it_is_the_same_file()
    {
        AssertChanges(true, () => _workspace.LoadRawImage(_picture));
        AssertChanges(true, () => _workspace.LoadRawImage(_picture));
        AssertChanges(true, () => _workspace.LoadWalkSourceImage(_picture));
        AssertChanges(true, () => _workspace.SetBakedWalkSheet(new WalkBakeResult(new SKBitmap(8, 8), new WalkSheetConfig())));
    }

    [Fact]
    public void Adding_and_removing_a_part_are_changes()
    {
        AssertChanges(true, () => _workspace.SetPartOverride(CharacterPartKind.MainTail, _picture, false));
        AssertChanges(true, () => _workspace.RemovePartOverride(CharacterPartKind.MainTail));
    }

    [Fact]
    public void Moving_a_guide_or_a_joint_is_a_change_until_it_is_moved_back()
    {
        CharacterRigConfig rig = _workspace.RigConfig;
        AssertChanges(true, () => _workspace.RigConfig = new CharacterRigConfig { NeckPivotY = 0.31 });
        AssertChanges(true, () => _workspace.SplitBounds = new PartSplitBounds { HeadBottomY = 0.31 });
        AssertChanges(true, () => _workspace.EnableAutoSplit = false);

        _workspace.RigConfig = rig;
        AssertChanges(false, () =>
        {
            _workspace.RigConfig = new CharacterRigConfig { NeckPivotY = 0.31 };
            _workspace.RigConfig = rig;
        });
    }

    [Fact]
    public void Names_and_settings_typed_in_the_window_are_changes()
    {
        StudioWorkSnapshot before = Take();

        Assert.False(before.IsSameWorkAs(Take(name: "Mèo khác")));
        Assert.False(before.IsSameWorkAs(Take(cleanup: new ImageCleanupOptions { AntiHaloPasses = 7 })));
        Assert.False(before.IsSameWorkAs(Take(walk: new WalkProjectSettings { Fps = 23 })));
    }

    private void AssertChanges(bool isChange, Action edit)
    {
        StudioWorkSnapshot before = Take();
        edit();
        Assert.Equal(isChange, !before.IsSameWorkAs(Take()));
    }

    private StudioWorkSnapshot Take(
        string name = "Mèo", ImageCleanupOptions? cleanup = null, WalkProjectSettings? walk = null)
        => new(_workspace, cleanup ?? _workspace.CleanupOptions, walk ?? _workspace.WalkSettings, "cat", name);
}
