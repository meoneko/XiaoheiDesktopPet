using System.IO;

namespace XiaoheiDesktopPet.Services;

public static class DataRoot
{
    private const string PortableFolderName = "Data";
    private const string FallbackFolderName = "XiaoheiDesktopPet";

    public static string Resolve(string appDirectory, string localAppDataDirectory)
    {
        string portable = Path.Combine(appDirectory, PortableFolderName);
        return CanWrite(portable) ? portable : Path.Combine(localAppDataDirectory, FallbackFolderName);
    }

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
