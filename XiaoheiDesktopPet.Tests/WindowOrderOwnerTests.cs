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
    [InlineData(@"(?<!IDesktopStage)\.KeepOnTop\(", "Services/GameGuard.cs")]
    [InlineData(@"Win32Interop\.EnsureAboveTaskbar\(", "MainWindow.cs")]
    public void Window_order_has_one_way_in(string call, string onlyCaller)
    {
        string root = RepositoryPathLocator.FindRepoRoot();
        string[] folders = { "Controls", "Engine", "Models", "Services", "UI" };

        string[] callers = Directory.GetFiles(root, "*.cs")
            .Concat(folders.SelectMany(folder => Directory.GetFiles(Path.Combine(root, folder), "*.cs")))
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), call)
                .Select(_ => Path.GetRelativePath(root, file).Replace('\\', '/')))
            .ToArray();

        Assert.Equal(new[] { onlyCaller }, callers);
    }
}
