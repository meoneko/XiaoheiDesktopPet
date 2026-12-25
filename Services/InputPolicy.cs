using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

public static class InputPolicy
{
    public static InputLevel Decide(PetSettings settings, ForegroundApp app)
    {
        if (settings.ManualShield || settings.ProtectedApps.Contains(app.ProcessName))
        {
            return InputLevel.Shield;
        }

        if (!settings.KeyboardReaction)
        {
            return InputLevel.Off;
        }

        // An app that cannot be identified may be anything, so it never gets the key codes.
        if ((app.ProcessName == null) || app.IsClassicConsole || settings.TerminalApps.Contains(app.ProcessName))
        {
            return InputLevel.Anonymous;
        }

        return InputLevel.Normal;
    }
}
