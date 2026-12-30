namespace XiaoheiDesktopPet.Characters;

/// <summary>
/// Event payload raised when the active character pack is hot-reloaded from disk.
/// </summary>
public sealed class CharacterPackReloadedEventArgs : EventArgs
{
    public string CharacterId { get; }
    public CharacterSpritePack? Pack { get; }

    public CharacterPackReloadedEventArgs(string characterId, CharacterSpritePack? pack)
    {
        CharacterId = characterId;
        Pack = pack;
    }
}
