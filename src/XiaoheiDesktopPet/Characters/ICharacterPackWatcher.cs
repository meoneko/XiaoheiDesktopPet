namespace XiaoheiDesktopPet.Characters;

public interface ICharacterPackWatcher
{
    event EventHandler? AvailablePacksChanged;

    event EventHandler<CharacterPackReloadedEventArgs>? ActivePackReloaded;

    void StartWatching();

    void StopWatching();
}
