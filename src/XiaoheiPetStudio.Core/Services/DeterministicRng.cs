using System;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Bit-for-bit deterministic SplitMix64 pseudo-random number generator with Box-Muller
/// normal sampling, independent of .NET runtime <see cref="Random"/> implementation details.
/// </summary>
public sealed class DeterministicRng
{
    private const double InvTwoPow53 = 1.0 / (1UL << 53);

    private ulong _state;
    private bool _hasSpareNormal;
    private double _spareNormal;

    public DeterministicRng(int seed)
    {
        _state = unchecked((ulong)(long)seed);
        if (_state == 0UL)
        {
            _state = 0x9E3779B97F4A7C15UL;
        }
    }

    public ulong NextUInt64()
    {
        ulong z = (_state += 0x9E3779B97F4A7C15UL);
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>
    /// Returns a uniform double in [0, 1).
    /// </summary>
    public double NextDouble()
    {
        return (NextUInt64() >> 11) * InvTwoPow53;
    }

    /// <summary>
    /// Returns a uniform integer in [0, maxExclusive).
    /// </summary>
    public int NextInt(int maxExclusive)
    {
        if (maxExclusive <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Upper bound must be positive.");
        }

        return (int)(NextUInt64() % (uint)maxExclusive);
    }

    /// <summary>
    /// Returns a standard normal N(0, 1) variate via Box-Muller transform.
    /// </summary>
    public double NextGaussian()
    {
        if (_hasSpareNormal)
        {
            _hasSpareNormal = false;
            return _spareNormal;
        }

        double u1 = Math.Max(1e-12, NextDouble());
        double u2 = NextDouble();
        double mag = Math.Sqrt(-2.0 * Math.Log(u1));
        double angle = 2.0 * Math.PI * u2;

        _spareNormal = mag * Math.Sin(angle);
        _hasSpareNormal = true;
        return mag * Math.Cos(angle);
    }
}
