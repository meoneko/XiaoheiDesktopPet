using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;

namespace XiaoheiDesktopPet.Input;

public static class InputPolicy
{
    public static InputLevel Decide(PetSettings settings, ForegroundApp app, FieldState field)
    {
        if (settings.ManualShield || settings.ProtectedApps.Contains(app.ProcessName) || (field == FieldState.Password))
        {
            return InputLevel.Shield;
        }

        if (!settings.KeyboardReaction)
        {
            return InputLevel.Off;
        }

        // An app that cannot be identified may be anything, so it never gets the key codes.
        // Only a finished "not a password" answer lets the key codes through.
        if ((field != FieldState.Plain)
            || (app.ProcessName == null)
            || app.IsClassicConsole
            || settings.TerminalApps.Contains(app.ProcessName))
        {
            return InputLevel.Anonymous;
        }

        return InputLevel.Normal;
    }
}
