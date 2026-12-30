using System.IO;
using System.Windows.Media.Imaging;
using XiaoheiDesktopPet.Contracts;
using XiaoheiDesktopPet.Engine;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Reads and validates character pack metadata and DecodePixelHeight-capped bitmaps from disk
/// without locking source files so Studio exports can overwrite them at any time.
/// </summary>
internal sealed class CharacterPackDiskReader
{
    private static readonly string[] RecognizedSpriteFiles =
    {
        "main_body.png",
        "main_head.png",
        "main_head_core.png",
        "main_idle.png",
        "mini_rig_base.png",
        "mini_idle.png"
    };

    private readonly int _maxDecodePixelHeight;

    public CharacterPackDiskReader(int maxDecodePixelHeight)
    {
        _maxDecodePixelHeight = maxDecodePixelHeight;
    }

    public DiscoveredCharacterPack? TryInspectPackDirectory(string packDir)
    {
        string folderName = Path.GetFileName(packDir);
        // The Studio keeps an export in progress in a folder whose name starts with a dot.
        if (string.IsNullOrWhiteSpace(folderName) || folderName.StartsWith('.'))
        {
            return null;
        }

        if (!HasAnyRecognizedSpriteFile(packDir))
        {
            return null;
        }

        if (!TryReadRigConfig(Path.Combine(packDir, "rig.json"), out CharacterRigConfig rig))
        {
            return null;
        }

        if (!TryReadAnimationConfig(Path.Combine(packDir, "anim.json"), out CharacterAnimationConfig? anim))
        {
            return null;
        }

        string characterId = !string.IsNullOrWhiteSpace(anim?.CharacterId) ? anim.CharacterId : folderName;
        string displayName = !string.IsNullOrWhiteSpace(anim?.DisplayName) ? anim.DisplayName : folderName;
        string badgeColorHex = !string.IsNullOrWhiteSpace(anim?.BadgeColorHex) ? anim.BadgeColorHex : "#1E1D23";

        return new DiscoveredCharacterPack
        {
            CharacterId = characterId,
            DisplayName = displayName,
            BadgeColorHex = badgeColorHex,
            PackDirectory = packDir,
            Rig = rig,
            Animation = anim
        };
    }

    public CharacterSpritePack? TryLoadPack(string charactersRootDirectory, string skinId)
    {
        string charDir = Path.Combine(charactersRootDirectory, skinId);
        if (!Directory.Exists(charDir))
        {
            return null;
        }

        if (!TryReadRigConfig(Path.Combine(charDir, "rig.json"), out CharacterRigConfig rig))
        {
            return null;
        }

        if (!TryReadAnimationConfig(Path.Combine(charDir, "anim.json"), out CharacterAnimationConfig? animation))
        {
            return null;
        }

        var walkFrames = new List<BitmapSource>();
        for (int i = 1; i <= 8; i++)
        {
            BitmapSource? wf = LoadPngCapped(Path.Combine(charDir, $"main_walk_{i}.png"));
            if (wf != null)
            {
                walkFrames.Add(wf);
            }
        }

        BitmapSource? walkSheetBitmap = null;
        IReadOnlyList<BitmapSource> walkSheetFrames = Array.Empty<BitmapSource>();
        if ((animation?.WalkSheet != null) && !string.IsNullOrWhiteSpace(animation.WalkSheet.File))
        {
            walkSheetBitmap = LoadPngCapped(Path.Combine(charDir, animation.WalkSheet.File));
            walkSheetFrames = WalkSheetSlicer.SliceFrames(walkSheetBitmap, animation.WalkSheet);
        }

        var pack = new CharacterSpritePack
        {
            SkinId = skinId,
            Rig = rig,
            Animation = animation,
            MainBody = LoadPngCapped(Path.Combine(charDir, "main_body.png")),
            MainHead = LoadPngCapped(Path.Combine(charDir, "main_head.png")),
            MainHeadCore = LoadPngCapped(Path.Combine(charDir, "main_head_core.png")),
            MainEarLeft = LoadPngCapped(Path.Combine(charDir, "main_ear_l.png")),
            MainEarRight = LoadPngCapped(Path.Combine(charDir, "main_ear_r.png")),
            MainTail = LoadPngCapped(Path.Combine(charDir, "main_tail.png")),
            MiniRigBase = LoadPngCapped(Path.Combine(charDir, "mini_rig_base.png")),
            MainIdle = LoadPngCapped(Path.Combine(charDir, "main_idle.png")),
            WalkSheetBitmap = walkSheetBitmap,
            WalkSheetFrames = walkSheetFrames,
            MainWalkFrames = walkFrames,
            MainSleep = LoadPngCapped(Path.Combine(charDir, "main_sleep.png")),
            MainFly = LoadPngCapped(Path.Combine(charDir, "main_fly.png")),
            MiniIdle = LoadPngCapped(Path.Combine(charDir, "mini_idle.png")),
            MiniHappy = LoadPngCapped(Path.Combine(charDir, "mini_happy.png")),
            MiniSleep = LoadPngCapped(Path.Combine(charDir, "mini_sleep.png")),
            MiniFly = LoadPngCapped(Path.Combine(charDir, "mini_fly.png"))
        };

        return (pack.HasMain || pack.HasMini) ? pack : null;
    }

    private static bool HasAnyRecognizedSpriteFile(string packDir)
    {
        foreach (string fileName in RecognizedSpriteFiles)
        {
            string filePath = Path.Combine(packDir, fileName);
            if (File.Exists(filePath) && HasValidPngHeader(filePath))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasValidPngHeader(string filePath)
    {
        try
        {
            Span<byte> header = stackalloc byte[8];
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            int read = stream.Read(header);
            return (read == 8)
                && (header[0] == 0x89)
                && (header[1] == 0x50)
                && (header[2] == 0x4E)
                && (header[3] == 0x47)
                && (header[4] == 0x0D)
                && (header[5] == 0x0A)
                && (header[6] == 0x1A)
                && (header[7] == 0x0A);
        }
        catch
        {
            return false;
        }
    }

    private static bool TryReadRigConfig(string path, out CharacterRigConfig rig)
    {
        if (!File.Exists(path))
        {
            rig = new CharacterRigConfig();
            return true;
        }

        try
        {
            string json = ReadAllTextShared(path);
            rig = CharacterPackJsonSerializer.DeserializeRig(json);
            return true;
        }
        catch
        {
            rig = new CharacterRigConfig();
            return false;
        }
    }

    private static bool TryReadAnimationConfig(string path, out CharacterAnimationConfig? animation)
    {
        if (!File.Exists(path))
        {
            animation = null;
            return true;
        }

        try
        {
            string json = ReadAllTextShared(path);
            animation = CharacterPackJsonSerializer.DeserializeAnimation(json);
            return true;
        }
        catch
        {
            animation = null;
            return false;
        }
    }

    private static string ReadAllTextShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private BitmapSource? LoadPngCapped(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            byte[] fileBytes;
            using (var fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                fileBytes = new byte[fileStream.Length];
                fileStream.ReadExactly(fileBytes);
            }

            int sourceHeight = ReadSourcePixelHeight(fileBytes);
            if (sourceHeight <= 0)
            {
                return null;
            }

            using var memStream = new MemoryStream(fileBytes, writable: false);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            if (sourceHeight > _maxDecodePixelHeight)
            {
                bmp.DecodePixelHeight = _maxDecodePixelHeight;
            }

            bmp.StreamSource = memStream;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private static int ReadSourcePixelHeight(byte[] fileBytes)
    {
        using var headerStream = new MemoryStream(fileBytes, writable: false);
        BitmapDecoder decoder = BitmapDecoder.Create(
            headerStream,
            BitmapCreateOptions.DelayCreation,
            BitmapCacheOption.None);

        return decoder.Frames.Count > 0 ? decoder.Frames[0].PixelHeight : 0;
    }
}
