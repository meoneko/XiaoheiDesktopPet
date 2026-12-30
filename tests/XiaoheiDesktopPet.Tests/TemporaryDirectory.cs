using System;
using System.IO;
using System.Threading;

namespace XiaoheiDesktopPet.Tests;

internal sealed class TemporaryDirectory : IDisposable
{
    private const int DeleteAttempts = 50;
    private const int RetryMilliseconds = 100;

    public string Path { get; } = System.IO.Path.Combine(
        System.IO.Path.GetTempPath(),
        "XiaoheiDesktopPet.Tests",
        Guid.NewGuid().ToString("N"));

    public TemporaryDirectory()
    {
        Directory.CreateDirectory(Path);
    }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    // Windows can hold on to a program for a moment after it has exited.
    public void Dispose()
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Delete(Path, recursive: true);
                return;
            }
            catch (Exception exception)
                when ((attempt < DeleteAttempts) && (exception is IOException or UnauthorizedAccessException))
            {
                Thread.Sleep(RetryMilliseconds);
            }
        }
    }
}
