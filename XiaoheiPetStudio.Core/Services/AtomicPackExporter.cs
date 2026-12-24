using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Exports cleaned, tightly cropped transparent PNG assets alongside validated
/// rig.json and anim.json metadata atomically into the target character directory.
/// </summary>
public sealed class AtomicPackExporter
{
    public const string RigFileName = "rig.json";
    public const string AnimationFileName = "anim.json";

    private const int PngEncodingQuality = 100;
    private static readonly UTF8Encoding Utf8WithoutBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly ImageCleanupService _cleanupService;
    private readonly PartSplitterService _partSplitter;

    public AtomicPackExporter(ImageCleanupService cleanupService, PartSplitterService? partSplitter = null)
    {
        _cleanupService = cleanupService ?? throw new ArgumentNullException(nameof(cleanupService));
        _partSplitter = partSplitter ?? new PartSplitterService();
    }

    public CharacterPackExportResult Export(CharacterPackExportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequest(request);

        string outputRoot = Path.GetFullPath(request.OutputRootDirectory);
        Directory.CreateDirectory(outputRoot);

        string characterId = request.CharacterId.Trim();
        string targetDirectory = Path.Combine(outputRoot, characterId);
        string stagingDirectory = Path.Combine(outputRoot, $".staging_{characterId}_{Guid.NewGuid():N}");

        var exportedFiles = new List<string>();
        var animationConfig = new CharacterAnimationConfig
        {
            CharacterId = characterId,
            DisplayName = string.IsNullOrWhiteSpace(request.DisplayName) ? characterId : request.DisplayName.Trim(),
            BadgeColorHex = string.IsNullOrWhiteSpace(request.BadgeColorHex)
                ? CharacterPackExportRequest.DefaultBadgeColorHex
                : request.BadgeColorHex.Trim(),
            WalkSheet = request.WalkSheet
        };

        try
        {
            Directory.CreateDirectory(stagingDirectory);

            StageImages(request, stagingDirectory, exportedFiles);
            StageMetadataFiles(request.RigConfig, animationConfig, stagingDirectory, exportedFiles);
            CommitStagedDirectory(stagingDirectory, targetDirectory);

            return new CharacterPackExportResult
            {
                CharacterDirectory = targetDirectory,
                ExportedFiles = exportedFiles,
                RigConfig = request.RigConfig,
                AnimationConfig = animationConfig
            };
        }
        catch
        {
            TryDeleteDirectory(stagingDirectory);
            throw;
        }
    }

    private static void ValidateRequest(CharacterPackExportRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CharacterId))
        {
            throw new ArgumentException("CharacterId is required.", nameof(request));
        }

        string trimmedId = request.CharacterId.Trim();
        foreach (char c in trimmedId)
        {
            bool isAllowed = char.IsLetterOrDigit(c) || (c == '-') || (c == '_');
            if (!isAllowed)
            {
                throw new ArgumentException(
                    "CharacterId may only contain letters, digits, hyphens, and underscores.",
                    nameof(request));
            }
        }

        if (string.IsNullOrWhiteSpace(request.OutputRootDirectory))
        {
            throw new ArgumentException("OutputRootDirectory is required.", nameof(request));
        }

        bool hasRaw = request.RawSourceImage is not null;
        bool hasOverrides = (request.PartOverrides is not null) && (request.PartOverrides.Count > 0);
        bool hasWalkSheet = request.WalkSheetBitmap is not null;
        if (!hasRaw && !hasOverrides && !hasWalkSheet)
        {
            throw new ArgumentException(
                "At least a RawSourceImage, PartOverride, or WalkSheetBitmap must be provided.",
                nameof(request));
        }
    }

    private void StageImages(
        CharacterPackExportRequest request,
        string stagingDirectory,
        List<string> exportedFiles)
    {
        bool idleOverridden = (request.PartOverrides is not null)
            && request.PartOverrides.ContainsKey(CharacterPartKind.MainIdle);

        if (request.RawSourceImage is not null)
        {
            using SKBitmap cleaned = _cleanupService.Process(request.RawSourceImage, request.CleanupOptions);
            if (!idleOverridden)
            {
                string idleFileName = CharacterPartCatalog.GetFileName(CharacterPartKind.MainIdle);
                WritePng(cleaned, Path.Combine(stagingDirectory, idleFileName));
                exportedFiles.Add(idleFileName);
            }

            if (request.SplitBounds is not null)
            {
                using SplitPartSet splitParts = _partSplitter.Split(cleaned, request.SplitBounds);
                foreach (KeyValuePair<CharacterPartKind, SKBitmap> part in splitParts.EnumerateParts())
                {
                    bool partOverridden = (request.PartOverrides is not null)
                        && request.PartOverrides.ContainsKey(part.Key);
                    if (partOverridden)
                    {
                        continue;
                    }

                    string fileName = CharacterPartCatalog.GetFileName(part.Key);
                    bool shouldFillMainHead = request.FillEyeSocketsSclera
                        && ((part.Key == CharacterPartKind.MainHeadCore)
                            || (part.Key == CharacterPartKind.MainHead));
                    if (shouldFillMainHead)
                    {
                        using SKBitmap filledHead = ScleraSocketFiller.CreateWithFilledMainHeadSockets(
                            part.Value,
                            request.RigConfig,
                            request.ScleraColorHex);
                        WritePng(filledHead, Path.Combine(stagingDirectory, fileName));
                    }
                    else
                    {
                        WritePng(part.Value, Path.Combine(stagingDirectory, fileName));
                    }

                    exportedFiles.Add(fileName);
                }
            }
        }

        if (request.PartOverrides is not null)
        {
            foreach (KeyValuePair<CharacterPartKind, PartImageSource> entry in request.PartOverrides)
            {
                string fileName = CharacterPartCatalog.GetFileName(entry.Key);
                ImageCleanupOptions partOptions = CreatePartCleanupOptions(
                    request.CleanupOptions,
                    entry.Value.RequiresBackgroundRemoval);

                using SKBitmap processed = _cleanupService.Process(entry.Value.Bitmap, partOptions);
                if (request.FillEyeSocketsSclera)
                {
                    if ((entry.Key == CharacterPartKind.MainHeadCore)
                        || (entry.Key == CharacterPartKind.MainHead))
                    {
                        ScleraSocketFiller.FillMainHeadSocketsInPlace(
                            processed,
                            request.RigConfig,
                            request.ScleraColorHex);
                    }
                    else if (entry.Key == CharacterPartKind.MiniRigBase)
                    {
                        ScleraSocketFiller.FillMiniSocketsInPlace(
                            processed,
                            request.RigConfig,
                            request.ScleraColorHex);
                    }
                }

                WritePng(processed, Path.Combine(stagingDirectory, fileName));
                exportedFiles.Add(fileName);
            }
        }

        if (request.WalkSheetBitmap is not null)
        {
            string walkFileName = ((request.WalkSheet is not null) && !string.IsNullOrWhiteSpace(request.WalkSheet.File))
                ? Path.GetFileName(request.WalkSheet.File.Trim())
                : WalkMeshBakeRequest.DefaultOutputFileName;

            WritePng(request.WalkSheetBitmap, Path.Combine(stagingDirectory, walkFileName));
            exportedFiles.Add(walkFileName);
        }
    }

    private static ImageCleanupOptions CreatePartCleanupOptions(
        ImageCleanupOptions baseOptions,
        bool requiresBackgroundRemoval)
    {
        return new ImageCleanupOptions
        {
            BackgroundColorTolerance = baseOptions.BackgroundColorTolerance,
            AntiHaloPasses = baseOptions.AntiHaloPasses,
            AntiHaloColorTolerance = baseOptions.AntiHaloColorTolerance,
            AlphaCutoff = baseOptions.AlphaCutoff,
            SkipBackgroundRemoval = !requiresBackgroundRemoval,
            CropToContentBounds = baseOptions.CropToContentBounds,
            CropPaddingPixels = baseOptions.CropPaddingPixels,
            TargetMaxWidth = baseOptions.TargetMaxWidth,
            TargetMaxHeight = baseOptions.TargetMaxHeight
        };
    }

    private static void StageMetadataFiles(
        CharacterRigConfig rigConfig,
        CharacterAnimationConfig animationConfig,
        string stagingDirectory,
        List<string> exportedFiles)
    {
        string rigJson = CharacterPackJsonSerializer.SerializeRig(rigConfig);
        File.WriteAllText(Path.Combine(stagingDirectory, RigFileName), rigJson, Utf8WithoutBom);
        exportedFiles.Add(RigFileName);

        string animJson = CharacterPackJsonSerializer.SerializeAnimation(animationConfig);
        File.WriteAllText(Path.Combine(stagingDirectory, AnimationFileName), animJson, Utf8WithoutBom);
        exportedFiles.Add(AnimationFileName);
    }

    private static void CommitStagedDirectory(string stagingDirectory, string targetDirectory)
    {
        if (!Directory.Exists(targetDirectory))
        {
            Directory.Move(stagingDirectory, targetDirectory);
            return;
        }

        // Move PNG assets before metadata JSONs so hot-reload watchers observing rig.json/anim.json
        // only see the updated pack once all bitmaps are already in place.
        string[] stagedFiles = Directory.GetFiles(stagingDirectory);
        var deferredMetadata = new List<string>();

        foreach (string stagedFile in stagedFiles)
        {
            string fileName = Path.GetFileName(stagedFile);
            bool isMetadata = string.Equals(fileName, RigFileName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, AnimationFileName, StringComparison.OrdinalIgnoreCase);

            if (isMetadata)
            {
                deferredMetadata.Add(stagedFile);
                continue;
            }

            File.Move(stagedFile, Path.Combine(targetDirectory, fileName), overwrite: true);
        }

        foreach (string metadataFile in deferredMetadata)
        {
            string fileName = Path.GetFileName(metadataFile);
            File.Move(metadataFile, Path.Combine(targetDirectory, fileName), overwrite: true);
        }

        TryDeleteDirectory(stagingDirectory);
    }

    private static void WritePng(SKBitmap bitmap, string outputPath)
    {
        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData encoded = image.Encode(SKEncodedImageFormat.Png, PngEncodingQuality);
        using FileStream stream = File.Open(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
        encoded.SaveTo(stream);
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Best-effort cleanup of temporary staging directory.
        }
    }
}
