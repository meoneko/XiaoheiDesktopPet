namespace XiaoheiDesktopPet.Services;

public interface ITrayIcon : IDisposable
{
    void ShowNotice(string message);

    // Null while the Privacy Shield is down.
    void ShowShield(string? reason);

    void ShowSafeMode(bool isOn);
}
