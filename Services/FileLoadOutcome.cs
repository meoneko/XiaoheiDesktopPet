namespace XiaoheiDesktopPet.Services;

public enum FileLoadOutcome
{
    Ok,
    RestoredFromBackup,
    LostWithoutBackup,
    NewerVersion,
    Inaccessible
}
