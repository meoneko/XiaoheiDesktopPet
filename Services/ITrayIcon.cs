namespace XiaoheiDesktopPet.Services;

public interface ITrayIcon : IDisposable
{
    void ShowNotice(string message);
}
