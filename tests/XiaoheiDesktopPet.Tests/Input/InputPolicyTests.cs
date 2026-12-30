using XiaoheiDesktopPet.Input;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class InputPolicyTests
{
    private static readonly PetSettings Lists = new()
    {
        TerminalApps = new AppList(new[] { "WindowsTerminal", "both" }),
        ProtectedApps = new AppList(new[] { "KeePassXC.exe", "both" })
    };

    [Theory]
    [InlineData("notepad", InputLevel.Normal)]
    [InlineData("windowsterminal", InputLevel.Anonymous)]
    [InlineData("WINDOWSTERMINAL.EXE", InputLevel.Anonymous)]
    [InlineData("keepassxc", InputLevel.Shield)]
    [InlineData("KeePassXC.exe", InputLevel.Shield)]
    [InlineData("both", InputLevel.Shield)]
    [InlineData(null, InputLevel.Anonymous)]
    public void The_app_in_front_decides_the_level(string? processName, InputLevel expected)
    {
        var app = new ForegroundApp(processName, IsClassicConsole: false);

        Assert.Equal(expected, InputPolicy.Decide(Lists, app, FieldState.Plain));
    }

    [Theory]
    [InlineData("ssh", InputLevel.Anonymous)]
    [InlineData("KeePassXC", InputLevel.Shield)]
    public void A_classic_console_window_is_a_terminal_whatever_program_runs_in_it(string processName, InputLevel expected)
    {
        var app = new ForegroundApp(processName, IsClassicConsole: true);

        Assert.Equal(expected, InputPolicy.Decide(Lists, app, FieldState.Plain));
    }

    [Theory]
    [InlineData("notepad")]
    [InlineData("WindowsTerminal")]
    [InlineData("KeePassXC")]
    [InlineData(null)]
    public void The_manual_switch_raises_the_shield_everywhere(string? processName)
    {
        PetSettings settings = Lists with { ManualShield = true };

        Assert.Equal(InputLevel.Shield, InputPolicy.Decide(settings, new ForegroundApp(processName, false), FieldState.Plain));
        Assert.Equal(
            InputLevel.Shield,
            InputPolicy.Decide(settings with { KeyboardReaction = false }, new ForegroundApp(processName, false), FieldState.Plain));
    }

    [Theory]
    [InlineData("notepad", InputLevel.Off)]
    [InlineData("WindowsTerminal", InputLevel.Off)]
    [InlineData(null, InputLevel.Off)]
    [InlineData("KeePassXC", InputLevel.Shield)]
    public void With_keyboard_reaction_off_nothing_is_read_and_a_protected_app_still_covers_the_eyes(
        string? processName, InputLevel expected)
    {
        PetSettings settings = Lists with { KeyboardReaction = false };

        Assert.Equal(expected, InputPolicy.Decide(settings, new ForegroundApp(processName, false), FieldState.Plain));
    }
}
