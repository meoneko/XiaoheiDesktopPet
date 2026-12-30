using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

// The real window is not reachable from a headless test, so its source is checked instead.
public sealed class WindowOrderOwnerTests
{
    [Theory]
    [InlineData(@"(?<!IDesktopStage)\.KeepOnTop\(", "XiaoheiDesktopPet/Runtime/GameGuard.cs")]
    [InlineData(@"Win32Interop\.EnsureAboveTaskbar\(", "XiaoheiDesktopPet/Runtime/MainWindow.cs")]
    [InlineData(@"Win32Interop\.KeepDeskStageOnTop\(", "XiaoheiDesktopPet/Runtime/Program.cs")]
    public void Window_order_has_one_way_in(string call, string onlyCaller)
    {
        string root = Path.Combine(RepositoryPathLocator.FindRepoRoot(), "src");
        string[] projects = { "XiaoheiDesktopPet", "XiaoheiDesktopPet.DeskStage" };

        string[] callers = projects
            .SelectMany(project => Directory.GetFiles(Path.Combine(root, project), "*.cs", SearchOption.AllDirectories))
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), call)
                .Select(_ => Path.GetRelativePath(root, file).Replace('\\', '/')))
            .Distinct()
            .ToArray();

        Assert.Equal(new[] { onlyCaller }, callers);
    }

    [Fact]
    public void The_desk_stage_window_never_raises_itself()
    {
        string folder = Path.Combine(RepositoryPathLocator.FindRepoRoot(), "src", "XiaoheiDesktopPet.DeskStage");

        Assert.All(
            Directory.GetFiles(folder, "*.cs"),
            file => Assert.DoesNotMatch(@"TopMost\s*=\s*true|HWND_TOPMOST|BringToFront\(", File.ReadAllText(file)));
    }
}
