namespace XiaoheiDesktopPet.Services;

public interface IFrameClock : IDisposable
{
    double ElapsedSeconds { get; }

    void Start(Action onFrame);
}
