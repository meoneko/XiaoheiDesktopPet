using System.Diagnostics;
using System.IO;
using System.Text.Json;
using XiaoheiDesktopPet.Companion;

namespace XiaoheiDesktopPet.Connectors;

// What can be learned about Claude Code without running it: a program on the search path is not ours to start.
public sealed record ClaudeCodeInstall(bool IsPresent, Version? Version)
{
    private const string NativeName = "claude.exe";
    private const string NpmLauncherName = "claude.cmd";

    // The oldest of those on the search path, since they all read the same config.
    public static ClaudeCodeInstall Find(string searchPath)
    {
        bool isPresent = false;
        Version? oldest = null;
        foreach (string entry in searchPath.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string folder = entry.Trim().Trim('"');
            // A relative entry would mean whatever the pet's current folder happens to hold.
            if (!Path.IsPathFullyQualified(folder))
            {
                continue;
            }

            try
            {
                Version? version;
                if (File.Exists(Path.Combine(folder, NativeName)))
                {
                    version = Parse(FileVersionInfo.GetVersionInfo(Path.Combine(folder, NativeName)).ProductVersion);
                }
                else if (File.Exists(Path.Combine(folder, NpmLauncherName)))
                {
                    version = PackageVersion(folder);
                }
                else
                {
                    continue;
                }

                isPresent = true;
                if ((version != null) && ((oldest == null) || (version < oldest)))
                {
                    oldest = version;
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
            }
        }

        return new ClaudeCodeInstall(isPresent, oldest);
    }

    private static Version? PackageVersion(string folder)
    {
        string package = Path.Combine(folder, "node_modules", "@anthropic-ai", "claude-code", "package.json");
        if (!File.Exists(package))
        {
            return null;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(package));
            return (document.RootElement.ValueKind == JsonValueKind.Object)
                && CompanionEventReader.TryText(document.RootElement, "version", out string version)
                ? Parse(version)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static Version? Parse(string? text)
        => Version.TryParse(text, out Version? version) && (version.Build >= 0)
            ? new Version(version.Major, version.Minor, version.Build)
            : null;
}
