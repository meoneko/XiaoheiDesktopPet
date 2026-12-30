using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

public sealed class KeyFilter
{
    public const int NeutralKey = 0;

    private readonly HashSet<int> _heldKeys = new();

    // Returns what the pet may see of the stroke: a key code, the neutral key, or nothing.
    public int? Press(KeyStroke stroke, InputLevel level)
    {
        if (!stroke.IsDown)
        {
            _heldKeys.Remove(stroke.Key);
            return null;
        }

        // Auto-repeat while held, and modifiers on their own, are not typing.
        if (!_heldKeys.Add(stroke.Key) || IsModifier(stroke.Key) || (level is InputLevel.Off or InputLevel.Shield))
        {
            return null;
        }

        return level == InputLevel.Normal ? stroke.Key : NeutralKey;
    }

    public void Reset() => _heldKeys.Clear();

    private static bool IsModifier(int key) => key is
        0x10 or 0x11 or 0x12 or        // VK_SHIFT, VK_CONTROL, VK_MENU (Alt)
        0xA0 or 0xA1 or                // VK_LSHIFT, VK_RSHIFT
        0xA2 or 0xA3 or                // VK_LCONTROL, VK_RCONTROL
        0xA4 or 0xA5 or                // VK_LMENU, VK_RMENU
        0x5B or 0x5C;                  // VK_LWIN, VK_RWIN
}
