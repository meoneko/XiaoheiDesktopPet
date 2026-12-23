namespace XiaoheiDesktopPet.Services;

/// <summary>
/// Injectable debounce scheduler seam so hot-reload timing can be verified deterministically in tests.
/// </summary>
public interface IDebounceScheduler : IDisposable
{
    /// <summary>
    /// Schedules <paramref name="callback"/> after <paramref name="delay"/>, cancelling any prior pending callback.
    /// </summary>
    void Schedule(TimeSpan delay, Action callback);
}
