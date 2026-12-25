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
}
