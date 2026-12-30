namespace XiaoheiDesktopPet.World;

/// <summary>
/// The hearts, stars and floating words around the pets: how they appear, drift and fade.
/// </summary>
internal sealed class ParticleField
{
    private readonly List<Particle> _particles = new();
    private readonly Random _rng;

    public IReadOnlyList<Particle> Particles => _particles;

    public ParticleField(Random rng)
    {
        _rng = rng;
    }

    public void Step(double dt, double worldTime)
    {
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Life -= dt;
            if (!p.IsAlive)
            {
                _particles.RemoveAt(i);
                continue;
            }

            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Rotation += p.AngularVelocity * dt;

            if (p.Kind is ParticleKind.HitStar or ParticleKind.Tear)
            {
                p.Vy += 420 * dt;
            }
            else if (p.Kind == ParticleKind.SleepZ)
            {
                p.X += Math.Sin(worldTime * 3.0 + p.Y * 0.05) * 18 * dt;
            }
        }
    }

    public void SpawnBurst(double x, double y, ParticleKind kind, int count, Color color)
    {
        for (int i = 0; i < count; i++)
        {
            double angle = _rng.NextDouble() * Math.PI * 2.0;
            double speed = 55 + _rng.NextDouble() * 145;
            _particles.Add(new Particle
            {
                Kind = kind,
                X = x,
                Y = y,
                Vx = Math.Cos(angle) * speed,
                Vy = Math.Sin(angle) * speed - 65,
                Life = 0.65 + _rng.NextDouble() * 0.45,
                MaxLife = 1.1,
                Size = 7 + _rng.NextDouble() * 6,
                Rotation = _rng.NextDouble() * 360,
                AngularVelocity = (_rng.NextDouble() - 0.5) * 260,
                Color = color
            });
        }
    }

    public void SpawnFloatingText(double x, double y, string text, Color color, double stageWidth)
    {
        _particles.Add(new Particle
        {
            Kind = ParticleKind.FloatingText,
            X = Math.Clamp(x, 120, stageWidth - 120),
            Y = Math.Max(48, y),
            Vx = 0,
            Vy = -34,
            Life = 1.65,
            MaxLife = 1.65,
            Size = 15,
            Color = color,
            Text = text
        });
    }

    public void SpawnKeyPop(PetEntity cat)
    {
        _particles.Add(new Particle
        {
            Kind = ParticleKind.KeyPop,
            X = cat.X + (_rng.NextDouble() - 0.5) * 44,
            Y = cat.HeadTopY - 6,
            Vx = (_rng.NextDouble() - 0.5) * 38,
            Vy = -65 - _rng.NextDouble() * 35,
            Life = 0.65,
            MaxLife = 0.65,
            Size = 14,
            Color = Color.FromRgb(255, 138, 165)
        });
    }

    public void SpawnSleepZ(PetEntity pet)
    {
        _particles.Add(new Particle
        {
            Kind = ParticleKind.SleepZ,
            X = pet.X + pet.EffectiveRadius * 0.55,
            Y = pet.HeadTopY,
            Vx = 12,
            Vy = -26,
            Life = 1.6,
            MaxLife = 1.6,
            Size = 13,
            Color = Color.FromRgb(118, 138, 210),
            Text = "z"
        });
    }
}
