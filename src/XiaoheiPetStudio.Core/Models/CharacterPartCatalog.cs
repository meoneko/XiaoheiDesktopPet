using System;
using System.Collections.Generic;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Maps canonical character part kinds to their pack filenames and Vietnamese UI labels.
/// </summary>
public static class CharacterPartCatalog
{
    private static readonly IReadOnlyDictionary<CharacterPartKind, string> FileNames =
        new Dictionary<CharacterPartKind, string>
        {
            [CharacterPartKind.MainIdle] = "main_idle.png",
            [CharacterPartKind.MainBody] = "main_body.png",
            [CharacterPartKind.MainHead] = "main_head.png",
            [CharacterPartKind.MainHeadCore] = "main_head_core.png",
            [CharacterPartKind.MainEarLeft] = "main_ear_l.png",
            [CharacterPartKind.MainEarRight] = "main_ear_r.png",
            [CharacterPartKind.MainTail] = "main_tail.png",
            [CharacterPartKind.MainSleep] = "main_sleep.png",
            [CharacterPartKind.MainFly] = "main_fly.png",
            [CharacterPartKind.MiniRigBase] = "mini_rig_base.png",
            [CharacterPartKind.MiniIdle] = "mini_idle.png",
            [CharacterPartKind.MiniHappy] = "mini_happy.png",
            [CharacterPartKind.MiniSleep] = "mini_sleep.png",
            [CharacterPartKind.MiniFly] = "mini_fly.png"
        };

    private static readonly IReadOnlyDictionary<CharacterPartKind, string> DisplayLabels =
        new Dictionary<CharacterPartKind, string>
        {
            [CharacterPartKind.MainIdle] = "Ảnh chính (Idle)",
            [CharacterPartKind.MainBody] = "Thân nhân vật (Body)",
            [CharacterPartKind.MainHead] = "Đầu đầy đủ (Head)",
            [CharacterPartKind.MainHeadCore] = "Lõi đầu không tai (Head Core)",
            [CharacterPartKind.MainEarLeft] = "Tai trái (Ear Left)",
            [CharacterPartKind.MainEarRight] = "Tai phải (Ear Right)",
            [CharacterPartKind.MainTail] = "Đuôi (Tail)",
            [CharacterPartKind.MainSleep] = "Tư thế ngủ (Sleep)",
            [CharacterPartKind.MainFly] = "Tư thế bay (Fly)",
            [CharacterPartKind.MiniRigBase] = "Bé phụ - Cơ bản (Mini Rig)",
            [CharacterPartKind.MiniIdle] = "Bé phụ - Đứng yên (Mini Idle)",
            [CharacterPartKind.MiniHappy] = "Bé phụ - Vui vẻ (Mini Happy)",
            [CharacterPartKind.MiniSleep] = "Bé phụ - Ngủ (Mini Sleep)",
            [CharacterPartKind.MiniFly] = "Bé phụ - Bay (Mini Fly)"
        };

    // The pet draws these over one another in one rectangle, so each must keep the canvas it was drawn on.
    public static bool IsBodyLayer(CharacterPartKind kind) => kind is
        CharacterPartKind.MainBody or CharacterPartKind.MainHead or CharacterPartKind.MainHeadCore
        or CharacterPartKind.MainEarLeft or CharacterPartKind.MainEarRight or CharacterPartKind.MainTail;

    public static string GetFileName(CharacterPartKind kind)
    {
        if (FileNames.TryGetValue(kind, out string? fileName))
        {
            return fileName;
        }

        throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported character part kind.");
    }

    public static string GetDisplayLabel(CharacterPartKind kind)
    {
        if (DisplayLabels.TryGetValue(kind, out string? label))
        {
            return label;
        }

        return kind.ToString();
    }
}
