using System.Diagnostics;

namespace XiaoheiDesktopPet.Services;

public sealed class WpfFrameClock : IFrameClock
{
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
    private EventHandler? _renderingHandler;

    public double ElapsedSeconds => _stopwatch.Elapsed.TotalSeconds;

    public void Start(Action onFrame)
    {
        _renderingHandler = (_, _) => onFrame();
        CompositionTarget.Rendering += _renderingHandler;
    }

    public void Dispose()
    {
        CompositionTarget.Rendering -= _renderingHandler;
        _renderingHandler = null;
    }
}
