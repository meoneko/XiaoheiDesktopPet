namespace XiaoheiDesktopPet.Platform;

public enum FileLoadOutcome
{
    Ok,
    RestoredFromBackup,
    LostWithoutBackup,
    NewerVersion,
    Inaccessible
}
