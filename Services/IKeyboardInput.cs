namespace XiaoheiDesktopPet.Services;

public interface IKeyboardInput : IDisposable
{
    bool IsEnabled { get; set; }

    event Action? KeyPressed;

    void Start();
}
