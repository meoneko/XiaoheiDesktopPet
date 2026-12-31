using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
            if (!HasCharacter(file => exportedFiles.Contains(file) || File.Exists(Path.Combine(targetDirectory, file))))
            {
                throw new InvalidOperationException(
                    "The pet cannot show this pack: add a character picture, or a body and a head, or a mini character.");
            }

            CommitStagedDirectory(stagingDirectory, targetDirectory, exportedFiles);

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

        SKRectI characterArea = SKRectI.Empty;
        if (request.RawSourceImage is not null)
        {
            using SKBitmap cleaned = _cleanupService.Process(
                request.RawSourceImage, request.CleanupOptions, out characterArea);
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
                using SKBitmap processed = _cleanupService.ProcessPart(
                    entry.Key, entry.Value, request.CleanupOptions, request.RawSourceImage, characterArea);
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

    private static void CommitStagedDirectory(
        string stagingDirectory,
        string targetDirectory,
        IReadOnlyCollection<string> exportedFiles)
    {
        if (!Directory.Exists(targetDirectory))
        {
            Directory.Move(stagingDirectory, targetDirectory);
            return;
        }

        string backupDirectory = stagingDirectory + "_backup";
        Directory.CreateDirectory(backupDirectory);
        var undo = new Stack<Action>();
        try
        {
            // Copied before the first change, so that a running pet sees a half-written pack for as short as possible.
            string[] stagedFiles = Directory.GetFiles(stagingDirectory).OrderBy(IsMetadata).ToArray();
            foreach (string fileName in stagedFiles.Select(file => Path.GetFileName(file)))
            {
                if (File.Exists(Path.Combine(targetDirectory, fileName)))
                {
                    File.Copy(Path.Combine(targetDirectory, fileName), Path.Combine(backupDirectory, fileName));
                }
            }

            foreach (string layer in FindOldLayers(targetDirectory, exportedFiles))
            {
                string backup = Path.Combine(backupDirectory, Path.GetFileName(layer));
                AtomicFileWriter.Move(layer, backup);
                undo.Push(() => AtomicFileWriter.Move(backup, layer));
            }

            // Metadata last, so hot-reload watchers of rig.json and anim.json find every bitmap in place.
            foreach (string stagedFile in stagedFiles)
            {
                string target = Path.Combine(targetDirectory, Path.GetFileName(stagedFile));
                Replace(stagedFile, target, Path.Combine(backupDirectory, Path.GetFileName(stagedFile)), undo);
            }
        }
        catch
        {
            if (UndoAll(undo))
            {
                TryDeleteDirectory(backupDirectory);
            }

            throw;
        }

        TryDeleteDirectory(backupDirectory);
        TryDeleteDirectory(stagingDirectory);
    }

    // One locked file must not keep the others from coming back; the backup then stays on disk.
    private static bool UndoAll(Stack<Action> undo)
    {
        bool isComplete = true;
        while (undo.TryPop(out Action? stepBack))
        {
            try
            {
                stepBack();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                isComplete = false;
            }
        }

        return isComplete;
    }

    private static void Replace(string stagedFile, string target, string backup, Stack<Action> undo)
    {
        AtomicFileWriter.Move(stagedFile, target);
        undo.Push(File.Exists(backup) ? () => AtomicFileWriter.Move(backup, target) : () => File.Delete(target));
    }

    // The pet prefers layers to the whole picture, so layers of an earlier export would hide the new character.
    private static IEnumerable<string> FindOldLayers(string targetDirectory, IReadOnlyCollection<string> exportedFiles)
    {
        string[] layers = Enum.GetValues<CharacterPartKind>()
            .Where(CharacterPartCatalog.IsBodyLayer)
            .Select(CharacterPartCatalog.GetFileName)
            .ToArray();
        return HasMainCharacter(exportedFiles.Contains)
            ? layers.Except(exportedFiles).Select(layer => Path.Combine(targetDirectory, layer)).Where(File.Exists)
            : Array.Empty<string>();
    }

    private static bool HasCharacter(Func<string, bool> hasFile)
        => HasMainCharacter(hasFile)
            || hasFile(CharacterPartCatalog.GetFileName(CharacterPartKind.MiniRigBase))
            || hasFile(CharacterPartCatalog.GetFileName(CharacterPartKind.MiniIdle));

    private static bool HasMainCharacter(Func<string, bool> hasFile)
    {
        bool Has(CharacterPartKind kind) => hasFile(CharacterPartCatalog.GetFileName(kind));
        return Has(CharacterPartKind.MainIdle)
            || (Has(CharacterPartKind.MainBody) && (Has(CharacterPartKind.MainHead) || Has(CharacterPartKind.MainHeadCore)));
    }

    private static bool IsMetadata(string path)
    {
        string fileName = Path.GetFileName(path);
        return string.Equals(fileName, RigFileName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(fileName, AnimationFileName, StringComparison.OrdinalIgnoreCase);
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
