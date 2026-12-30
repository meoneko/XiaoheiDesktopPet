using System.IO;
using System.Security.Cryptography;

namespace XiaoheiDesktopPet.Companion;

public static class CompanionToken
{
    public const string FileName = "companion-token";

    private const int RandomBytes = 32;

    // Reads only, for a caller that must not change the data folder.
    public static string? TryRead(string dataRoot)
    {
        try
        {
            return Stored(Path.Combine(dataRoot, FileName));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Null when the token can be neither read nor written.
    public static string? LoadOrCreate(string dataRoot)
    {
        string path = Path.Combine(dataRoot, FileName);
        string temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            if (Stored(path) is string stored)
            {
                return stored;
            }

            Directory.CreateDirectory(dataRoot);
            string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(RandomBytes));
            // Moved into place whole, so a crash never leaves half a token under the real name.
            File.WriteAllText(temporaryPath, token);
            File.Move(temporaryPath, path, overwrite: true);
            return token;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            TryDelete(temporaryPath);
        }
    }

    // Null when there is no file or it holds no token; a file that cannot be read throws, and is kept.
    private static string? Stored(string path)
    {
        try
        {
            string text = File.ReadAllText(path);
            return (text.Length == RandomBytes * 2) && text.All(char.IsAsciiHexDigit) ? text : null;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
