namespace XiaoheiDesktopPet.Models;

public sealed record SoundLevel(int Volume = SoundLevel.MaxVolume, bool Muted = false)
{
    public const int MaxVolume = 100;

    public float Gain => Muted ? 0f : Volume / (float)MaxVolume;
}
