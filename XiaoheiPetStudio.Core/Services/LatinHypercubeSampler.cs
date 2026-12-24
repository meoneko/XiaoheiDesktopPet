using System;
using System.Collections.Generic;
using System.Threading;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Pure-C# deterministic Latin Hypercube Sampler generating well-stratified candidate vectors
/// in the unit hypercube [0, 1]^D.
/// </summary>
public sealed class LatinHypercubeSampler
{
    public IReadOnlyList<double[]> Sample(
        int sampleCount,
        int dimensions,
        DeterministicRng rng,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rng);

        if (sampleCount <= 0)
        {
            return Array.Empty<double[]>();
        }

        if (dimensions <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dimensions), "Dimensions must be positive.");
        }

        var samples = new double[sampleCount][];
        for (int i = 0; i < sampleCount; i++)
        {
            samples[i] = new double[dimensions];
        }

        var permutation = new int[sampleCount];
        double stratumWidth = 1.0 / sampleCount;

        for (int d = 0; d < dimensions; d++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            for (int i = 0; i < sampleCount; i++)
            {
                permutation[i] = i;
            }

            // Fisher-Yates shuffle for stratified column permutation.
            for (int i = sampleCount - 1; i > 0; i--)
            {
                int j = rng.NextInt(i + 1);
                (permutation[i], permutation[j]) = (permutation[j], permutation[i]);
            }

            for (int i = 0; i < sampleCount; i++)
            {
                double u = (permutation[i] + rng.NextDouble()) * stratumWidth;
                samples[i][d] = Math.Clamp(u, 0.0, 1.0);
            }
        }

        return samples;
    }
}
