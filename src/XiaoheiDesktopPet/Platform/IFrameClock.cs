namespace XiaoheiDesktopPet.Platform;

public interface IFrameClock : IDisposable
{
    double ElapsedSeconds { get; }

    void Start(Action onFrame);
}
