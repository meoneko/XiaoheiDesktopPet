using System.Collections.Generic;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeTrayIcon : ITrayIcon
{
    public int DisposeCount { get; private set; }
    public List<string> Notices { get; } = new();

    public string? ShieldReason { get; private set; }

    public void ShowNotice(string message) => Notices.Add(message);

    public void ShowShield(string? reason) => ShieldReason = reason;

    public void Dispose() => DisposeCount++;
}
