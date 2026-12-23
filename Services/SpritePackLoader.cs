using System.IO;
using System.Text.Json;
using System.Windows.Media.Imaging;

namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Normalized (0..1) pivot and eye-socket coordinates for 60fps multi-part puppet animation
/// on top of hand-painted Studio Ghibli PNG layers.
/// </summary>
public sealed class CharacterRigConfig
{
    public double MainCenterX { get; init; } = 0.5;
    public double NeckPivotX { get; init; } = 0.5;
    public double NeckPivotY { get; init; } = 0.55;
    public double TailPivotX { get; init; } = 0.72;
    public double TailPivotY { get; init; } = 0.84;
    public double EarLeftPivotX { get; init; } = 0.20;
    public double EarLeftPivotY { get; init; } = 0.24;
    public double EarRightPivotX { get; init; } = 0.64;
    public double EarRightPivotY { get; init; } = 0.24;

    public double MainLeftEyeX { get; init; } = 0.24;
    public double MainLeftEyeY { get; init; } = 0.37;
    public double MainRightEyeX { get; init; } = 0.60;
    public double MainRightEyeY { get; init; } = 0.37;
    public double MainEyeRx { get; init; } = 0.078;
    public double MainEyeRy { get; init; } = 0.062;

    public double MiniCenterX { get; init; } = 0.50;
    public double MiniLeftEyeX { get; init; } = 0.36;
    public double MiniLeftEyeY { get; init; } = 0.47;
    public double MiniRightEyeX { get; init; } = 0.72;
    public double MiniRightEyeY { get; init; } = 0.46;
    public double MiniEyeRx { get; init; } = 0.095;
    public double MiniEyeRy { get; init; } = 0.096;

    public string EyelidColorHex { get; init; } = "#2A272D";
    public string IrisColorHex { get; init; } = "#2C292F";
    public string PupilColorHex { get; init; } = "#141218";
    public string BlushColorHex { get; init; } = "#FF8FA3";
}

/// <summary>
/// Holds HiDPI transparent PNG puppet layers and special-state sprites for a character pack.
/// Loaded from Assets/Characters/&lt;skinId&gt;/ so new characters can be added simply by dropping a folder.
/// </summary>
public sealed class CharacterSpritePack
{
    public string SkinId { get; init; } = string.Empty;
    public CharacterRigConfig Rig { get; init; } = new();

    // Articulated 60fps puppet layers
    public BitmapSource? MainBody { get; init; }
    public BitmapSource? MainHead { get; init; }
    public BitmapSource? MainHeadCore { get; init; }
    public BitmapSource? MainEarLeft { get; init; }
    public BitmapSource? MainEarRight { get; init; }
    public BitmapSource? MainTail { get; init; }
    public BitmapSource? MiniRigBase { get; init; }

    // Full-pose sprites for special states (walk cycle / sleep / mid-air fly / fallback)
    public BitmapSource? MainIdle { get; init; }
    public IReadOnlyList<BitmapSource> MainWalkFrames { get; init; } = Array.Empty<BitmapSource>();
    public BitmapSource? MainSleep { get; init; }
    public BitmapSource? MainFly { get; init; }

    public BitmapSource? MiniIdle { get; init; }
    public BitmapSource? MiniHappy { get; init; }
    public BitmapSource? MiniSleep { get; init; }
    public BitmapSource? MiniFly { get; init; }

    public bool HasMainPuppet => MainBody != null && MainHead != null;
    public bool HasMain => HasMainPuppet || MainIdle != null;
    public bool HasMiniPuppet => MiniRigBase != null;
    public bool HasMini => HasMiniPuppet || MiniIdle != null;
}

/// <summary>
/// Discovers and caches Ghibli PNG puppet packs under Assets/Characters/&lt;skinId&gt;/.
/// Falls back gracefully (returns null) for skins that do not have a sprite pack yet.
/// </summary>
public static class SpritePackLoader
{
    private static readonly Dictionary<string, CharacterSpritePack?> _cache = new(StringComparer.OrdinalIgnoreCase);

    public static CharacterSpritePack? GetPack(string skinId)
    {
        if (string.IsNullOrWhiteSpace(skinId))
            return null;

        if (_cache.TryGetValue(skinId, out var cached))
            return cached;

        var pack = TryLoadPack(skinId);
        _cache[skinId] = pack;
        return pack;
    }

    private static CharacterSpritePack? TryLoadPack(string skinId)
    {
        string baseDir = AppContext.BaseDirectory;
        string charDir = Path.Combine(baseDir, "Assets", "Characters", skinId);
        if (!Directory.Exists(charDir))
        {
            charDir = Path.Combine(Environment.CurrentDirectory, "Assets", "Characters", skinId);
            if (!Directory.Exists(charDir))
                return null;
        }

        var rig = LoadRig(Path.Combine(charDir, "rig.json"));

        var walkFrames = new List<BitmapSource>();
        for (int i = 1; i <= 8; i++)
        {
            var wf = LoadPng(Path.Combine(charDir, $"main_walk_{i}.png"));
            if (wf != null)
                walkFrames.Add(wf);
        }

        var pack = new CharacterSpritePack
        {
            SkinId = skinId,
            Rig = rig,
            MainBody = LoadPng(Path.Combine(charDir, "main_body.png")),
            MainHead = LoadPng(Path.Combine(charDir, "main_head.png")),
            MainHeadCore = LoadPng(Path.Combine(charDir, "main_head_core.png")),
            MainEarLeft = LoadPng(Path.Combine(charDir, "main_ear_l.png")),
            MainEarRight = LoadPng(Path.Combine(charDir, "main_ear_r.png")),
            MainTail = LoadPng(Path.Combine(charDir, "main_tail.png")),
            MiniRigBase = LoadPng(Path.Combine(charDir, "mini_rig_base.png")),
            MainIdle = LoadPng(Path.Combine(charDir, "main_idle.png")),
            MainWalkFrames = walkFrames,
            MainSleep = LoadPng(Path.Combine(charDir, "main_sleep.png")),
            MainFly = LoadPng(Path.Combine(charDir, "main_fly.png")),
            MiniIdle = LoadPng(Path.Combine(charDir, "mini_idle.png")),
            MiniHappy = LoadPng(Path.Combine(charDir, "mini_happy.png")),
            MiniSleep = LoadPng(Path.Combine(charDir, "mini_sleep.png")),
            MiniFly = LoadPng(Path.Combine(charDir, "mini_fly.png"))
        };

        return (pack.HasMain || pack.HasMini) ? pack : null;
    }

    private static CharacterRigConfig LoadRig(string path)
    {
        if (!File.Exists(path))
            return new CharacterRigConfig();

        try
        {
            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<CharacterRigConfig>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new CharacterRigConfig();
        }
        catch
        {
            return new CharacterRigConfig();
        }
    }

    private static BitmapSource? LoadPng(string path)
    {
        if (!File.Exists(path))
            return null;

        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }
}
