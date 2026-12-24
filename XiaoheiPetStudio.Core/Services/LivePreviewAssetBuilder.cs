using System;
using System.Collections.Generic;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Builds a <see cref="LivePreviewAssetSet"/> from a <see cref="StudioWorkspaceService"/>
/// for headless preview rendering and Run Artifact generation.
/// </summary>
public sealed class LivePreviewAssetBuilder
{
    private readonly PartSplitterService _partSplitter;

    public LivePreviewAssetBuilder(PartSplitterService? partSplitter = null)
    {
        _partSplitter = partSplitter ?? new PartSplitterService();
    }

    public LivePreviewAssetBundle Build(StudioWorkspaceService workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);

        var owned = new List<IDisposable>();
        SKBitmap? idleFallback = workspace.CleanedPreviewBitmap;
        SplitPartSet? splitParts = null;

        if ((idleFallback is not null) && workspace.EnableAutoSplit)
        {
            splitParts = _partSplitter.Split(idleFallback, workspace.SplitBounds);
            owned.Add(splitParts);
        }

        SKBitmap? headCoreOverride = CreateOwnedOverride(workspace, CharacterPartKind.MainHeadCore, owned);
        SKBitmap? bodyOverride = CreateOwnedOverride(workspace, CharacterPartKind.MainBody, owned);
        SKBitmap? tailOverride = CreateOwnedOverride(workspace, CharacterPartKind.MainTail, owned);
        SKBitmap? earLeftOverride = CreateOwnedOverride(workspace, CharacterPartKind.MainEarLeft, owned);
        SKBitmap? earRightOverride = CreateOwnedOverride(workspace, CharacterPartKind.MainEarRight, owned);
        SKBitmap? mainIdleOverride = CreateOwnedOverride(workspace, CharacterPartKind.MainIdle, owned);

        if (mainIdleOverride is not null)
        {
            idleFallback = mainIdleOverride;
        }

        if ((splitParts is not null) && ((headCoreOverride is not null)
            || (bodyOverride is not null)
            || (tailOverride is not null)
            || (earLeftOverride is not null)
            || (earRightOverride is not null)))
        {
            var merged = new SplitPartSet(
                splitParts.MainHead.Copy(),
                (headCoreOverride ?? splitParts.MainHeadCore).Copy(),
                (earLeftOverride ?? splitParts.MainEarLeft).Copy(),
                (earRightOverride ?? splitParts.MainEarRight).Copy(),
                (bodyOverride ?? splitParts.MainBody).Copy(),
                (tailOverride ?? splitParts.MainTail).Copy());
            owned.Add(merged);
            splitParts = merged;
        }

        SKBitmap? sleepPose = CreateOwnedOverride(workspace, CharacterPartKind.MainSleep, owned);
        SKBitmap? flyPose = CreateOwnedOverride(workspace, CharacterPartKind.MainFly, owned);
        SKBitmap? miniBase = CreateOwnedOverride(workspace, CharacterPartKind.MiniRigBase, owned)
            ?? CreateOwnedOverride(workspace, CharacterPartKind.MiniIdle, owned);
        SKBitmap? miniSleep = CreateOwnedOverride(workspace, CharacterPartKind.MiniSleep, owned);
        SKBitmap? miniFly = CreateOwnedOverride(workspace, CharacterPartKind.MiniFly, owned);

        if (workspace.FillEyeSocketsSclera)
        {
            if (splitParts is not null)
            {
                ScleraSocketFiller.FillMainHeadSocketsInPlace(
                    splitParts.MainHeadCore,
                    workspace.RigConfig,
                    workspace.ScleraColorHex);
            }

            if (miniBase is not null)
            {
                ScleraSocketFiller.FillMiniSocketsInPlace(
                    miniBase,
                    workspace.RigConfig,
                    workspace.ScleraColorHex);
            }
        }

        var assetSet = new LivePreviewAssetSet
        {
            IdleFallback = idleFallback,
            SplitParts = splitParts,
            SleepPose = sleepPose,
            FlyPose = flyPose,
            WalkSheetBitmap = workspace.BakedWalkSheet?.SheetBitmap,
            WalkSheetConfig = workspace.BakedWalkSheet?.Config,
            MiniBase = miniBase,
            MiniSleep = miniSleep,
            MiniFly = miniFly
        };

        return new LivePreviewAssetBundle(assetSet, owned);
    }

    private static SKBitmap? CreateOwnedOverride(
        StudioWorkspaceService workspace,
        CharacterPartKind kind,
        List<IDisposable> owned)
    {
        SKBitmap? preview = workspace.CreatePartPreview(kind);
        if (preview is not null)
        {
            owned.Add(preview);
        }

        return preview;
    }
}
