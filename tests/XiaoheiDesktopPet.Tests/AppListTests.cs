using XiaoheiDesktopPet.Models;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class AppListTests
{
    [Fact]
    public void Blank_duplicate_path_and_exe_entries_are_normalized()
    {
        var list = new AppList(new[]
        {
            "  cmd.exe ", "CMD", "", "   ", ".exe", "\"C:\\Tools\\putty.EXE\"", "FluentTerminal.App"
        });

        Assert.Equal(new[] { "cmd", "putty", "FluentTerminal.App" }, list.Names);
    }

    [Fact]
    public void Adding_and_removing_ignore_case_and_the_exe_ending()
    {
        AppList list = new AppList(new[] { "cmd" }).Add("Cmd.exe").Add("pwsh.exe").Remove("CMD.EXE");

        Assert.Equal(new[] { "pwsh" }, list.Names);
    }

    [Fact]
    public void Lists_with_the_same_names_are_equal()
    {
        Assert.Equal(new AppList(new[] { "cmd", "pwsh" }), new AppList(new[] { "CMD.exe", "pwsh" }));
        Assert.NotEqual(new AppList(new[] { "cmd" }), new AppList(new[] { "cmd", "pwsh" }));
    }
}
