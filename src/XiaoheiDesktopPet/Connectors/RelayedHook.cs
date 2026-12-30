namespace XiaoheiDesktopPet.Connectors;

// The only things of a hook's payload that leave the relay, besides the source.
public sealed record RelayedHook(string SessionId, string Event, string Folder);
