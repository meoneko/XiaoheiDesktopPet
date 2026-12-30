using System.Diagnostics;
using System.IO;

namespace XiaoheiDesktopPet.Characters;

/// <summary>
/// Pure-WPF launcher that resolves and starts <c>XiaoheiPetStudio.exe</c> as an independent process
/// pre-pointed at the active character pack directory, keeping XiaoheiDesktopPet 100% SkiaSharp-free.
/// </summary>
public sealed class PetStudioLauncher
{
    private const string StudioExecutableName = "XiaoheiPetStudio.exe";
    private const string StudioTargetFramework = "net10.0-windows";

    // From XiaoheiDesktopPet/bin/<configuration>/<framework>/win-x64 up to the folder that holds both projects.
    private const int MaxSiblingSearchDepth = 6;

    private readonly IStudioStarter _studioStarter;
    private readonly string _baseDirectory;

    public PetStudioLauncher(IStudioStarter? studioStarter = null, string? baseDirectory = null)
    {
        _studioStarter = studioStarter ?? new StudioStarter();
        _baseDirectory = string.IsNullOrWhiteSpace(baseDirectory) ? AppContext.BaseDirectory : baseDirectory;
    }

    public string? ResolveStudioExecutablePath()
    {
        string directPath = Path.Combine(_baseDirectory, StudioExecutableName);
        if (File.Exists(directPath))
        {
            return directPath;
        }

        // Support running from XiaoheiDesktopPet/bin/<Config>/net10.0-windows alongside a sibling XiaoheiPetStudio project build.
        DirectoryInfo? dir = new DirectoryInfo(_baseDirectory);
        for (int depth = 0; (depth < MaxSiblingSearchDepth) && (dir != null); depth++)
        {
            string debugCandidate = Path.Combine(
                dir.FullName,
                "XiaoheiPetStudio",
                "bin",
                "Debug",
                StudioTargetFramework,
                StudioExecutableName);
            if (File.Exists(debugCandidate))
            {
                return debugCandidate;
            }

            string releaseCandidate = Path.Combine(
                dir.FullName,
                "XiaoheiPetStudio",
                "bin",
                "Release",
                StudioTargetFramework,
                StudioExecutableName);
            if (File.Exists(releaseCandidate))
            {
                return releaseCandidate;
            }

            dir = dir.Parent;
        }

        return null;
    }

    public static string BuildArguments(string? activeCharacterPackDirectory)
    {
        if (string.IsNullOrWhiteSpace(activeCharacterPackDirectory))
        {
            return string.Empty;
        }

        string trimmed = activeCharacterPackDirectory.Trim().TrimEnd('\\');
        return $"--character-dir \"{trimmed}\"";
    }

    public void CloseStarted() => _studioStarter.CloseStarted();

    public StudioLaunchResult Launch(string? activeCharacterPackDirectory)
    {
        string? exePath = ResolveStudioExecutablePath();
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return new StudioLaunchResult
            {
                Succeeded = false,
                ErrorMessage = "Không tìm thấy XiaoheiPetStudio.exe."
            };
        }

        string arguments = BuildArguments(activeCharacterPackDirectory);
        var startInfo = new ProcessStartInfo
        {
            FileName = exePath,
            Arguments = arguments,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(exePath) ?? _baseDirectory
        };

        try
        {
            bool started = _studioStarter.Start(startInfo);
            return new StudioLaunchResult
            {
                Succeeded = started,
                ExecutablePath = exePath,
                Arguments = arguments,
                ErrorMessage = started ? null : "Không thể khởi chạy XiaoheiPetStudio."
            };
        }
        catch (Exception ex)
        {
            return new StudioLaunchResult
            {
                Succeeded = false,
                ExecutablePath = exePath,
                Arguments = arguments,
                ErrorMessage = $"Lỗi mở XiaoheiPetStudio: {ex.Message}"
            };
        }
    }
}
