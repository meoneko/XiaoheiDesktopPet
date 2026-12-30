namespace XiaoheiDesktopPet.Models;

public enum ParticleKind
{
    Sparkle,
    Heart,
    SleepZ,
    KeyPop,
    HitStar,
    FloatingText,
    Tear,
    AngerMark,
    Exclamation
}

/// <summary>
/// Lightweight visual particle for hearts, sleep Zs, bowling strikes, and typing pops.
/// </summary>
public sealed class Particle
{
    public ParticleKind Kind { get; init; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Vx { get; set; }
    public double Vy { get; set; }
    public double Life { get; set; }
    public double MaxLife { get; init; }
    public double Size { get; init; }
    public double Rotation { get; set; }
    public double AngularVelocity { get; set; }
    public Color Color { get; init; }
    public string Text { get; init; } = string.Empty;

    public double Alpha => Math.Clamp(Life / Math.Max(0.001, MaxLife), 0.0, 1.0);
    public bool IsAlive => Life > 0;
}
