using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace XiaoheiDesktopPet.Tests;

internal static class DeskStageFiles
{
    public static string Root => RepositoryPathLocator.FindRepoRoot();

    public static string Built => Path.Combine(Root, "src", "DeskStage.Web", "dist");

    // Relative to the repository, with forward slashes.
    public static IEnumerable<string> Under(string folder) => Directory
        .EnumerateFiles(Path.Combine(Root, folder), "*", SearchOption.AllDirectories)
        .Select(file => Path.GetRelativePath(Root, file).Replace('\\', '/'))
        .Where(file => !file.Contains("/node_modules/", StringComparison.Ordinal));
}
