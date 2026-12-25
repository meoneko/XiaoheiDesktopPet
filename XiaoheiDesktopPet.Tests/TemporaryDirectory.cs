using System;
using System.IO;

namespace XiaoheiDesktopPet.Tests;

internal sealed class TemporaryDirectory : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(
        System.IO.Path.GetTempPath(),
        "XiaoheiDesktopPet.Tests",
        Guid.NewGuid().ToString("N"));

    public TemporaryDirectory()
    {
        Directory.CreateDirectory(Path);
    }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
