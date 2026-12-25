namespace XiaoheiDesktopPet.Models;

public static class DefaultApps
{
    public static AppList Terminals { get; } = new(new[]
    {
        "WindowsTerminal", "cmd", "powershell", "pwsh", "conhost", "wsl", "bash", "ubuntu", "ssh", "mintty",
        "alacritty", "wezterm-gui", "putty", "kitty", "Hyper", "Tabby", "MobaXterm", "Termius", "SecureCRT",
        "ConEmu64", "ConEmu", "FluentTerminal.App", "warp"
    });

    public static AppList Protected { get; } = new(new[]
    {
        "KeePass", "KeePassXC", "1Password", "Bitwarden", "ProtonPass", "NordPass", "Enpass",
        "keeperpasswordmanager", "identities", "robotaskbaricon", "LastPass", "pwsafe", "CredentialUIBroker"
    });

    // Asking these through UI Automation can hang them, so only the Win32 password style is checked.
    public static AppList PasswordStyleOnly { get; } = new(new[]
    {
        "WINWORD", "EXCEL", "POWERPNT", "OUTLOOK", "ONENOTE", "MSACCESS", "MSPUB", "VISIO", "WINPROJ",
        "Photoshop", "Illustrator", "InDesign", "AfterFX", "Adobe Premiere Pro", "Lightroom", "CorelDRW",
        "gimp-2.10", "gimp-3", "krita", "inkscape", "blender"
    });
}
