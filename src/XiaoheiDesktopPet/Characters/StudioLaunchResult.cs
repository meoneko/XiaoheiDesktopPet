namespace XiaoheiDesktopPet.Characters;

/// <summary>
/// Result of attempting to launch the companion XiaoheiPetStudio process.
/// </summary>
public sealed class StudioLaunchResult
{
    public bool Succeeded { get; init; }
    public string? ExecutablePath { get; init; }
    public string? Arguments { get; init; }
    public string? ErrorMessage { get; init; }
}
