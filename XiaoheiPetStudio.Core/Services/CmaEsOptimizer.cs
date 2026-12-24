using System;
using System.Collections.Generic;
using System.Threading;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Zero-dependency, deterministic pure-C# (mu, lambda) CMA-ES optimizer operating on [0, 1]^D.
/// Uses symmetric Jacobi eigendecomposition to maintain the full covariance matrix.
/// </summary>
public sealed class CmaEsOptimizer
{
    private const double MinSigma = 1e-6;
    private const double MaxSigma = 0.50;
    private const double MinEigenStdDev = 1e-6;

    public IReadOnlyList<(double[] Vector, double Score)> Minimize(
        double[] initialMean,
        double initialSigma,
        int generations,
        int populationSize,
        DeterministicRng rng,
        Func<double[], double> objective,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(initialMean);
        ArgumentNullException.ThrowIfNull(rng);
        ArgumentNullException.ThrowIfNull(objective);

        int dim = initialMean.Length;
        if (dim <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(initialMean), "Dimension must be positive.");
        }

        int lambda = populationSize > 0
            ? Math.Max(4, populationSize)
            : 4 + (int)Math.Floor(3.0 * Math.Log(dim));
        int mu = Math.Max(1, lambda / 2);

        double[] weights = BuildRecombinationWeights(mu, out double muEff);
        double cSigma = (muEff + 2.0) / (dim + muEff + 5.0);
        double dSigma = 1.0 + (2.0 * Math.Max(0.0, Math.Sqrt((muEff - 1.0) / (dim + 1.0)) - 1.0)) + cSigma;
        double cC = (4.0 + (muEff / dim)) / (dim + 4.0 + (2.0 * muEff / dim));
        double c1 = 2.0 / (Math.Pow(dim + 1.3, 2.0) + muEff);
        double cMu = Math.Min(
            1.0 - c1,
            2.0 * (muEff - 2.0 + (1.0 / muEff)) / (Math.Pow(dim + 2.0, 2.0) + muEff));
        double chiN = Math.Sqrt(dim) * (1.0 - (1.0 / (4.0 * dim)) + (1.0 / (21.0 * dim * dim)));

        var mean = new double[dim];
        for (int i = 0; i < dim; i++)
        {
            mean[i] = Math.Clamp(initialMean[i], 0.0, 1.0);
        }

        double sigma = Math.Clamp(initialSigma, MinSigma, MaxSigma);
        var pSigma = new double[dim];
        var pC = new double[dim];
        double[,] cov = CreateIdentity(dim);
        double[,] basis = CreateIdentity(dim);
        double[] stdDevs = CreateOnes(dim);

        var history = new List<(double[] Vector, double Score)>(Math.Max(1, generations) * lambda);
        var population = new (double[] X, double[] Y, double Score)[lambda];

        for (int gen = 0; gen < generations; gen++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if ((gen > 0) && ((gen % Math.Max(1, dim / 4)) == 0 || (gen < 4)))
            {
                ComputeJacobiEigen(cov, basis, stdDevs);
            }

            for (int k = 0; k < lambda; k++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var z = new double[dim];
                for (int d = 0; d < dim; d++)
                {
                    z[d] = rng.NextGaussian();
                }

                var y = new double[dim];
                var x = new double[dim];
                for (int r = 0; r < dim; r++)
                {
                    double sum = 0.0;
                    for (int c = 0; c < dim; c++)
                    {
                        sum += basis[r, c] * stdDevs[c] * z[c];
                    }

                    y[r] = sum;
                    x[r] = Math.Clamp(mean[r] + (sigma * sum), 0.0, 1.0);
                }

                double score = objective(x);
                population[k] = (x, y, score);
                history.Add((x, score));
            }

            Array.Sort(population, static (a, b) => a.Score.CompareTo(b.Score));

            var meanOld = (double[])mean.Clone();
            Array.Clear(mean, 0, dim);
            for (int i = 0; i < mu; i++)
            {
                double w = weights[i];
                double[] xi = population[i].X;
                for (int d = 0; d < dim; d++)
                {
                    mean[d] += w * xi[d];
                }
            }

            var meanStep = new double[dim];
            for (int d = 0; d < dim; d++)
            {
                meanStep[d] = (mean[d] - meanOld[d]) / Math.Max(MinSigma, sigma);
            }

            // Update isotropic/anisotropic evolution paths (p_sigma, p_c) and adapt step-size sigma.
            double[] invSqrtStep = MultiplyInvSqrtC(basis, stdDevs, meanStep);
            double psScale = Math.Sqrt(cSigma * (2.0 - cSigma) * muEff);
            double pSigmaNormSq = 0.0;
            for (int d = 0; d < dim; d++)
            {
                pSigma[d] = ((1.0 - cSigma) * pSigma[d]) + (psScale * invSqrtStep[d]);
                pSigmaNormSq += pSigma[d] * pSigma[d];
            }

            double pSigmaNorm = Math.Sqrt(pSigmaNormSq);
            double denom = Math.Sqrt(1.0 - Math.Pow(1.0 - cSigma, 2.0 * (gen + 1)));
            double hSigma = (pSigmaNorm / Math.Max(1e-12, denom)) < ((1.4 + (2.0 / (dim + 1.0))) * chiN)
                ? 1.0
                : 0.0;

            double pcScale = hSigma * Math.Sqrt(cC * (2.0 - cC) * muEff);
            for (int d = 0; d < dim; d++)
            {
                pC[d] = ((1.0 - cC) * pC[d]) + (pcScale * meanStep[d]);
            }

            UpdateCovariance(cov, pC, population, weights, mu, c1, cMu, cC, hSigma, meanOld, sigma);
            sigma = Math.Clamp(
                sigma * Math.Exp((cSigma / dSigma) * ((pSigmaNorm / chiN) - 1.0)),
                MinSigma,
                MaxSigma);
        }

        return history;
    }

    private static void UpdateCovariance(
        double[,] cov,
        double[] pC,
        (double[] X, double[] Y, double Score)[] population,
        double[] weights,
        int mu,
        double c1,
        double cMu,
        double cC,
        double hSigma,
        double[] meanOld,
        double sigma)
    {
        int dim = pC.Length;
        double rankOneFactor = (1.0 - hSigma) * cC * (2.0 - cC);
        double retention = (1.0 - c1 - cMu) + (c1 * rankOneFactor);
        double invSigma = 1.0 / Math.Max(MinSigma, sigma);

        for (int r = 0; r < dim; r++)
        {
            for (int c = r; c < dim; c++)
            {
                double rankMuSum = 0.0;
                for (int i = 0; i < mu; i++)
                {
                    double yr = (population[i].X[r] - meanOld[r]) * invSigma;
                    double yc = (population[i].X[c] - meanOld[c]) * invSigma;
                    rankMuSum += weights[i] * yr * yc;
                }

                double updated = (retention * cov[r, c]) + (c1 * pC[r] * pC[c]) + (cMu * rankMuSum);
                cov[r, c] = updated;
                cov[c, r] = updated;
            }
        }
    }

    private static double[] MultiplyInvSqrtC(double[,] basis, double[] stdDevs, double[] vec)
    {
        int dim = vec.Length;
        var proj = new double[dim];
        for (int c = 0; c < dim; c++)
        {
            double sum = 0.0;
            for (int r = 0; r < dim; r++)
            {
                sum += basis[r, c] * vec[r];
            }

            proj[c] = sum / Math.Max(MinEigenStdDev, stdDevs[c]);
        }

        var result = new double[dim];
        for (int r = 0; r < dim; r++)
        {
            double sum = 0.0;
            for (int c = 0; c < dim; c++)
            {
                sum += basis[r, c] * proj[c];
            }

            result[r] = sum;
        }

        return result;
    }

    /// <summary>
    /// Diagonalizes symmetric covariance matrix <paramref name="matrix"/> via cyclic Jacobi
    /// Givens rotations so sampling uses <c>B * diag(stdDevs)</c>.
    /// </summary>
    private static void ComputeJacobiEigen(double[,] matrix, double[,] eigenVectors, double[] stdDevs)
    {
        int n = stdDevs.Length;
        var a = (double[,])matrix.Clone();

        for (int r = 0; r < n; r++)
        {
            for (int c = 0; c < n; c++)
            {
                eigenVectors[r, c] = r == c ? 1.0 : 0.0;
            }
        }

        int maxSweeps = Math.Max(16, 8 * n * n);
        for (int sweep = 0; sweep < maxSweeps; sweep++)
        {
            int p = 0;
            int q = 1;
            double maxOffDiag = 0.0;
            for (int r = 0; r < n; r++)
            {
                for (int c = r + 1; c < n; c++)
                {
                    double val = Math.Abs(a[r, c]);
                    if (val > maxOffDiag)
                    {
                        maxOffDiag = val;
                        p = r;
                        q = c;
                    }
                }
            }

            if (maxOffDiag < 1e-10)
            {
                break;
            }

            double app = a[p, p];
            double aqq = a[q, q];
            double apq = a[p, q];
            double tau = (aqq - app) / (2.0 * apq);
            double t = tau >= 0.0
                ? 1.0 / (tau + Math.Sqrt(1.0 + (tau * tau)))
                : -1.0 / (-tau + Math.Sqrt(1.0 + (tau * tau)));
            double cos = 1.0 / Math.Sqrt(1.0 + (t * t));
            double sin = t * cos;

            a[p, p] = app - (t * apq);
            a[q, q] = aqq + (t * apq);
            a[p, q] = 0.0;
            a[q, p] = 0.0;

            for (int k = 0; k < n; k++)
            {
                if ((k == p) || (k == q))
                {
                    continue;
                }

                double akp = a[k, p];
                double akq = a[k, q];
                a[k, p] = (cos * akp) - (sin * akq);
                a[p, k] = a[k, p];
                a[k, q] = (sin * akp) + (cos * akq);
                a[q, k] = a[k, q];
            }

            for (int k = 0; k < n; k++)
            {
                double vkp = eigenVectors[k, p];
                double vkq = eigenVectors[k, q];
                eigenVectors[k, p] = (cos * vkp) - (sin * vkq);
                eigenVectors[k, q] = (sin * vkp) + (cos * vkq);
            }
        }

        for (int i = 0; i < n; i++)
        {
            stdDevs[i] = Math.Sqrt(Math.Max(MinEigenStdDev * MinEigenStdDev, a[i, i]));
        }
    }

    private static double[] BuildRecombinationWeights(int mu, out double muEff)
    {
        var weights = new double[mu];
        double sum = 0.0;
        for (int i = 0; i < mu; i++)
        {
            weights[i] = Math.Log(mu + 0.5) - Math.Log(i + 1.0);
            sum += weights[i];
        }

        double sqSum = 0.0;
        for (int i = 0; i < mu; i++)
        {
            weights[i] /= sum;
            sqSum += weights[i] * weights[i];
        }

        muEff = 1.0 / sqSum;
        return weights;
    }

    private static double[,] CreateIdentity(int n)
    {
        var m = new double[n, n];
        for (int i = 0; i < n; i++)
        {
            m[i, i] = 1.0;
        }

        return m;
    }

    private static double[] CreateOnes(int n)
    {
        var v = new double[n];
        Array.Fill(v, 1.0);
        return v;
    }
}
