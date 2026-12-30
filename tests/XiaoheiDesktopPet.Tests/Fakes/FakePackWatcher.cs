using System;
using XiaoheiDesktopPet.Characters;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakePackWatcher : ICharacterPackWatcher
{
    public bool FailOnStart { get; set; }
    public int StartCount { get; private set; }
    public int StopCount { get; private set; }
    public bool HasSubscribers => (AvailablePacksChanged != null) || (ActivePackReloaded != null);

    public event EventHandler? AvailablePacksChanged;
    public event EventHandler<CharacterPackReloadedEventArgs>? ActivePackReloaded;

    public void StartWatching()
    {
        StartCount++;
        if (FailOnStart)
        {
            throw new InvalidOperationException("Pack watcher failed.");
        }
    }

    public void StopWatching() => StopCount++;

    public void RaiseAvailablePacksChanged() => AvailablePacksChanged?.Invoke(this, EventArgs.Empty);

    public void RaiseActivePackReloaded()
        => ActivePackReloaded?.Invoke(this, new CharacterPackReloadedEventArgs("xiaohei", null));
}
