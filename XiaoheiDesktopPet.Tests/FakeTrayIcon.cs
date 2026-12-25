using System.Collections.Generic;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeTrayIcon : ITrayIcon
{
    public int DisposeCount { get; private set; }
    public List<string> Notices { get; } = new();

    public void ShowNotice(string message) => Notices.Add(message);

    public void Dispose() => DisposeCount++;
}
