using System;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeTrayIcon : IDisposable
{
    public int DisposeCount { get; private set; }

    public void Dispose() => DisposeCount++;
}
