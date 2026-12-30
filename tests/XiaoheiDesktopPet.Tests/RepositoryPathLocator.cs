using System;
using System.IO;

namespace XiaoheiDesktopPet.Tests;

/// <summary>
/// Locates the repository root directory during headless test runs.
/// </summary>
internal static class RepositoryPathLocator
{
    private const string SolutionFileName = "XiaoheiDesktopPet.sln";

    public static string FindRepoRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current != null)
        {
            string candidate = Path.Combine(current.FullName, SolutionFileName);
            if (File.Exists(candidate))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException($"Could not locate {SolutionFileName} above {AppContext.BaseDirectory}.");
    }
}
