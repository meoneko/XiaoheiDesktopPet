using System;
using System.Text.Json;

namespace XiaoheiDesktopPet.Contracts;

/// <summary>
/// Serializes and deserializes character pack metadata files (rig.json and anim.json).
/// </summary>
public static class CharacterPackJsonSerializer
{
    private static readonly JsonSerializerOptions RigOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private static readonly JsonSerializerOptions AnimationOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static string SerializeRig(CharacterRigConfig rig)
    {
        ArgumentNullException.ThrowIfNull(rig);
        return JsonSerializer.Serialize(rig, RigOptions);
    }

    public static CharacterRigConfig DeserializeRig(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new CharacterRigConfig();
        }

        return JsonSerializer.Deserialize<CharacterRigConfig>(json, RigOptions) ?? new CharacterRigConfig();
    }

    public static string SerializeAnimation(CharacterAnimationConfig animation)
    {
        ArgumentNullException.ThrowIfNull(animation);
        return JsonSerializer.Serialize(animation, AnimationOptions);
    }

    public static CharacterAnimationConfig DeserializeAnimation(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new CharacterAnimationConfig();
        }

        return JsonSerializer.Deserialize<CharacterAnimationConfig>(json, AnimationOptions)
            ?? new CharacterAnimationConfig();
    }
}
