using System;
using System.Collections.Generic;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Builds a <see cref="LivePreviewAssetSet"/> from a <see cref="StudioWorkspaceService"/>
/// for both headless preview rendering and the WPF Live Preview tab so renders stay identical.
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
        try
        {
            // A copy: the workspace disposes its own on the next clean-up while the preview still draws this one.
            SKBitmap? idleFallback = workspace.CleanedPreviewBitmap?.Copy();
            if (idleFallback is not null)
            {
                owned.Add(idleFallback);
            }

            SplitPartSet? splitParts = null;

            if ((idleFallback is not null) && workspace.EnableAutoSplit)
            {
                splitParts = _partSplitter.Split(idleFallback, workspace.SplitBounds);
                owned.Add(splitParts);
            }

            SKBitmap? headOverride = CreateOwnedOverride(workspace, CharacterPartKind.MainHead, owned);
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

            splitParts = MergeOrBuildOverrideSplitParts(
                splitParts,
                headOverride,
                headCoreOverride,
                earLeftOverride,
                earRightOverride,
                bodyOverride,
                tailOverride,
                owned);

            SKBitmap? sleepPose = CreateOwnedOverride(workspace, CharacterPartKind.MainSleep, owned);
            SKBitmap? flyPose = CreateOwnedOverride(workspace, CharacterPartKind.MainFly, owned);
            SKBitmap? miniBase = CreateOwnedOverride(workspace, CharacterPartKind.MiniRigBase, owned)
                ?? CreateOwnedOverride(workspace, CharacterPartKind.MiniIdle, owned);
            SKBitmap? miniHappy = CreateOwnedOverride(workspace, CharacterPartKind.MiniHappy, owned);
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
                    ScleraSocketFiller.FillMainHeadSocketsInPlace(
                        splitParts.MainHead,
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
                MiniHappy = miniHappy,
                MiniSleep = miniSleep,
                MiniFly = miniFly,
                DrawEyesOnIdleFallback = workspace.EnableAutoSplit
            };

            return new LivePreviewAssetBundle(assetSet, owned);
        }
        catch
        {
            foreach (IDisposable item in owned)
            {
                item.Dispose();
            }

            throw;
        }
    }

    private static SplitPartSet? MergeOrBuildOverrideSplitParts(
        SplitPartSet? splitParts,
        SKBitmap? headOverride,
        SKBitmap? headCoreOverride,
        SKBitmap? earLeftOverride,
        SKBitmap? earRightOverride,
        SKBitmap? bodyOverride,
        SKBitmap? tailOverride,
        List<IDisposable> owned)
    {
        bool hasAnyOverride = (headOverride is not null)
            || (headCoreOverride is not null)
            || (earLeftOverride is not null)
            || (earRightOverride is not null)
            || (bodyOverride is not null)
            || (tailOverride is not null);

        if ((splitParts is not null) && hasAnyOverride)
        {
            var merged = new SplitPartSet(
                (headOverride ?? splitParts.MainHead).Copy(),
                (headCoreOverride ?? splitParts.MainHeadCore).Copy(),
                (earLeftOverride ?? splitParts.MainEarLeft).Copy(),
                (earRightOverride ?? splitParts.MainEarRight).Copy(),
                (bodyOverride ?? splitParts.MainBody).Copy(),
                (tailOverride ?? splitParts.MainTail).Copy());
            owned.Add(merged);
            return merged;
        }

        SKBitmap? primaryHead = headCoreOverride ?? headOverride;
        if ((splitParts is null) && (bodyOverride is not null) && (primaryHead is not null))
        {
            int w = Math.Max(bodyOverride.Width, primaryHead.Width);
            int h = Math.Max(bodyOverride.Height, primaryHead.Height);
            var assembled = new SplitPartSet(
                (headOverride ?? primaryHead).Copy(),
                primaryHead.Copy(),
                earLeftOverride is not null ? earLeftOverride.Copy() : CreateEmptyTransparentBitmap(w, h),
                earRightOverride is not null ? earRightOverride.Copy() : CreateEmptyTransparentBitmap(w, h),
                bodyOverride.Copy(),
                tailOverride is not null ? tailOverride.Copy() : CreateEmptyTransparentBitmap(w, h));
            owned.Add(assembled);
            return assembled;
        }

        return splitParts;
    }

    private static SKBitmap CreateEmptyTransparentBitmap(int width, int height)
    {
        var bmp = new SKBitmap(Math.Max(1, width), Math.Max(1, height), SKColorType.Bgra8888, SKAlphaType.Unpremul);
        bmp.Erase(SKColors.Transparent);
        return bmp;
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
