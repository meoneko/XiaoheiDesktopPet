using System.IO;

namespace XiaoheiDesktopPet.Platform;

public static class DataRoot
{
    private const string PortableFolderName = "Data";
    private const string FallbackFolderName = "XiaoheiDesktopPet";

    public static string Resolve(string appDirectory, string localAppDataDirectory)
    {
        string[] candidates = Candidates(appDirectory, localAppDataDirectory);
        return CanWrite(candidates[0]) ? candidates[0] : candidates[1];
    }

    public static string[] Candidates(string appDirectory, string localAppDataDirectory)
        => new[]
        {
            Path.Combine(appDirectory, PortableFolderName),
            Path.Combine(localAppDataDirectory, FallbackFolderName)
        };

    private static bool CanWrite(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            string probePath = Path.Combine(directory, $"{Guid.NewGuid():N}.probe");
            using var probe = new FileStream(
                probePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
