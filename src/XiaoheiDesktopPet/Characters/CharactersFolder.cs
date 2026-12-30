using System.IO;

namespace XiaoheiDesktopPet.Characters;

/// <summary>
/// Finds the folder that holds the Character Packs, in a published app and in a development build.
/// </summary>
public static class CharactersFolder
{
    // From src/<project>/bin/<configuration>/<framework>/win-x64/publish up to the root of the repository.
    private const int MaxWorkspaceSearchDepth = 8;
    private const string SolutionFileName = "XiaoheiDesktopPet.sln";

    public static string Resolve(string baseDirectory, string currentDirectory)
    {
        // When running from a dev build output (e.g. bin/Debug/net10.0-windows), prefer the live workspace
        // Assets/Characters folder so Studio and AI Connector exports trigger hot-reload immediately.
        string? workspaceChars = TryFindWorkspaceCharactersRoot(baseDirectory)
            ?? TryFindWorkspaceCharactersRoot(currentDirectory);
        if (workspaceChars is not null)
        {
            return workspaceChars;
        }

        string baseDirChars = Path.Combine(baseDirectory, "Assets", "Characters");
        if (Directory.Exists(baseDirChars))
        {
            return baseDirChars;
        }

        string currentDirChars = Path.Combine(currentDirectory, "Assets", "Characters");
        if (Directory.Exists(currentDirChars))
        {
            return currentDirChars;
        }

        return baseDirChars;
    }

    private static string? TryFindWorkspaceCharactersRoot(string startDirectory)
    {
        if (string.IsNullOrWhiteSpace(startDirectory))
        {
            return null;
        }

        DirectoryInfo? current = new DirectoryInfo(startDirectory);
        for (int depth = 0; (depth < MaxWorkspaceSearchDepth) && (current != null); depth++)
        {
            bool isRepoRoot = File.Exists(Path.Combine(current.FullName, SolutionFileName));
            if (isRepoRoot)
            {
                string candidate = Path.Combine(current.FullName, "Assets", "Characters");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
            }

            current = current.Parent;
        }

        return null;
    }
}
