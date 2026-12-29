using System.Collections.Generic;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeTrayIcon : ITrayIcon
{
    public int DisposeCount { get; private set; }
    public List<string> Notices { get; } = new();

    public string? ShieldReason { get; private set; }
    public bool IsSafeMode { get; private set; }

    public string? NoticeLink { get; private set; }

    public void ShowNotice(string message, string? link = null)
    {
        Notices.Add(message);
        NoticeLink = link;
    }

    public void ShowShield(string? reason) => ShieldReason = reason;

    public void ShowSafeMode(bool isOn) => IsSafeMode = isOn;

    public void Dispose() => DisposeCount++;
}
