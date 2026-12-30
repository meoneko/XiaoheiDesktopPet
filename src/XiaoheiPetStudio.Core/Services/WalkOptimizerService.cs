using System;
using System.Collections.Generic;
using System.Threading;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Eureka-style two-tier walk optimizer: screens thousands of <see cref="GaitProfile"/>
/// candidates via deterministic seeded LHS + pure-C# CMA-ES on Tier-1 analytic metrics,
/// then bakes and scores top-K finalists on Tier-2 pixel metrics.
/// </summary>
public sealed class WalkOptimizerService
{
    private const double InitialCmaSigma = 0.22;
    private const double MinCandidateDistance = 0.035;

    private readonly WalkCycleBakerService _walkBaker;
    private readonly WalkQualityMetricsService _metricsService;
    private readonly WalkObjectiveEvaluator _evaluator;
    private readonly LatinHypercubeSampler _lhsSampler;
    private readonly CmaEsOptimizer _cmaEs;

    public WalkOptimizerService(
        WalkCycleBakerService walkBaker,
        WalkQualityMetricsService? metricsService = null,
        WalkObjectiveEvaluator? evaluator = null,
        LatinHypercubeSampler? lhsSampler = null,
        CmaEsOptimizer? cmaEs = null)
    {
        _walkBaker = walkBaker ?? throw new ArgumentNullException(nameof(walkBaker));
        _metricsService = metricsService ?? new WalkQualityMetricsService();
        _evaluator = evaluator ?? new WalkObjectiveEvaluator();
        _lhsSampler = lhsSampler ?? new LatinHypercubeSampler();
        _cmaEs = cmaEs ?? new CmaEsOptimizer();
    }

    public WalkOptimizationResult Optimize(
        WalkOptimizationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.SourceImage);
        cancellationToken.ThrowIfCancellationRequested();

        GaitProfile baselineProfile = (request.BaselineProfile ?? GaitProfile.CreateDefault()).Normalized();
        OptimizationObjective objective = (request.Objective ?? new OptimizationObjective()).Normalized();
        int topK = Math.Clamp(request.TopKFinalists, 1, 10);
        int tier1Samples = Math.Clamp(request.Tier1SamplesPerCycle, 24, 360);
        int lhsCount = Math.Max(0, request.LhsSamples);
        int generations = Math.Max(1, request.CmaEsGenerations);

        var rng = new DeterministicRng(request.Seed);
        var archive = new List<Tier1Entry>();

        double EvaluateVectorTier1(double[] vec)
        {
            cancellationToken.ThrowIfCancellationRequested();
            GaitProfile profile = _evaluator.Decode(vec, baselineProfile);
            WalkTier1Metrics t1 = _metricsService.ComputeTier1Analytic(request.BoneRig, profile, tier1Samples);
            double fidelity = _evaluator.ComputeFidelityPenalty(profile, baselineProfile, objective);
            double score = _evaluator.ScoreTier1(t1, fidelity, objective);
            archive.Add(new Tier1Entry((double[])vec.Clone(), profile, t1, fidelity, score));
            return score;
        }

        double[] baselineVec = _evaluator.Encode(baselineProfile);
        EvaluateVectorTier1(baselineVec);

        IReadOnlyList<double[]> lhsVectors = _lhsSampler.Sample(
            lhsCount,
            WalkObjectiveEvaluator.SearchDimensions,
            rng,
            cancellationToken);

        double bestSeedScore = archive[0].Score;
        double[] bestSeedVec = baselineVec;

        for (int i = 0; i < lhsVectors.Count; i++)
        {
            double score = EvaluateVectorTier1(lhsVectors[i]);
            if (score < bestSeedScore)
            {
                bestSeedScore = score;
                bestSeedVec = lhsVectors[i];
            }
        }

        _cmaEs.Minimize(
            bestSeedVec,
            InitialCmaSigma,
            generations,
            request.CmaEsPopulationSize,
            rng,
            EvaluateVectorTier1,
            cancellationToken);

        int tier1Evaluations = archive.Count;
        archive.Sort(static (a, b) => a.Score.CompareTo(b.Score));

        List<Tier1Entry> finalists = SelectDiverseTopK(archive, topK);

        WalkTier1Metrics baselineT1 = _metricsService.ComputeTier1Analytic(
            request.BoneRig,
            baselineProfile,
            tier1Samples);
        double baselineFidelity = _evaluator.ComputeFidelityPenalty(baselineProfile, baselineProfile, objective);
        double baselineTier1Score = _evaluator.ScoreTier1(baselineT1, baselineFidelity, objective);
        WalkOptimizationCandidate baselineCandidate = EvaluateTier2Candidate(
            request,
            baselineProfile,
            baselineT1,
            baselineFidelity,
            baselineTier1Score,
            label: "Baseline",
            objective,
            cancellationToken,
            out WalkBakeResult baselineBake);

        var scoredFinalists = new List<(WalkOptimizationCandidate Candidate, WalkBakeResult Bake)>(finalists.Count);
        try
        {
            for (int i = 0; i < finalists.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var item = finalists[i];
                WalkOptimizationCandidate cand = EvaluateTier2Candidate(
                    request,
                    item.Profile,
                    item.Metrics,
                    item.Fidelity,
                    item.Score,
                    label: $"Candidate #{i + 1}",
                    objective,
                    cancellationToken,
                    out WalkBakeResult bake);
                scoredFinalists.Add((cand, bake));
            }

            scoredFinalists.Sort(static (a, b) => a.Candidate.TotalScore.CompareTo(b.Candidate.TotalScore));
            // The finalists were picked on the first tier alone, and the pixels can still speak for the old gait.
            if (baselineCandidate.TotalScore < scoredFinalists[0].Candidate.TotalScore)
            {
                scoredFinalists[^1].Bake.Dispose();
                scoredFinalists.RemoveAt(scoredFinalists.Count - 1);
                scoredFinalists.Insert(0, (baselineCandidate, baselineBake));
            }
            else
            {
                baselineBake.Dispose();
            }

            var ranked = new List<WalkOptimizationCandidate>(scoredFinalists.Count);
            for (int i = 0; i < scoredFinalists.Count; i++)
            {
                WalkOptimizationCandidate c = scoredFinalists[i].Candidate;
                ranked.Add(new WalkOptimizationCandidate
                {
                    Rank = i + 1,
                    Label = $"Rank #{i + 1}",
                    GaitProfile = c.GaitProfile,
                    Tier1Metrics = c.Tier1Metrics,
                    Tier2Metrics = c.Tier2Metrics,
                    Tier1Score = c.Tier1Score,
                    Tier2Score = c.Tier2Score,
                    FidelityPenalty = c.FidelityPenalty,
                    TotalScore = c.TotalScore
                });
            }

            WalkBakeResult winningBake = scoredFinalists[0].Bake;
            for (int i = 1; i < scoredFinalists.Count; i++)
            {
                scoredFinalists[i].Bake.Dispose();
            }

            return new WalkOptimizationResult
            {
                Seed = request.Seed,
                PresetName = objective.PresetName,
                Tier1Evaluations = tier1Evaluations,
                Tier2Evaluations = ranked.Count,
                Baseline = baselineCandidate,
                Winner = ranked[0],
                TopKCandidates = ranked,
                WinningBake = winningBake
            };
        }
        catch
        {
            baselineBake.Dispose();
            for (int i = 0; i < scoredFinalists.Count; i++)
            {
                scoredFinalists[i].Bake.Dispose();
            }

            throw;
        }
    }

    private WalkOptimizationCandidate EvaluateTier2Candidate(
        WalkOptimizationRequest request,
        GaitProfile profile,
        WalkTier1Metrics tier1,
        double fidelityPenalty,
        double tier1Score,
        string label,
        OptimizationObjective objective,
        CancellationToken cancellationToken,
        out WalkBakeResult bake)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var bakeRequest = new WalkMeshBakeRequest
        {
            SourceImage = request.SourceImage,
            BoneRig = request.BoneRig,
            GaitProfile = profile,
            FrameCount = request.FrameCount,
            Fps = request.Fps,
            FrameWidth = request.FrameWidth,
            FrameHeight = request.FrameHeight,
            RequiresBackgroundRemoval = request.RequiresBackgroundRemoval,
            EyeTrackingInWalk = request.EyeTrackingInWalk,
            EyeSockets = request.EyeSockets,
            CleanupOptions = request.CleanupOptions
        };

        WalkBakeResult candidateBake = _walkBaker.BakeFromMesh(bakeRequest, cancellationToken);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            WalkTier2Metrics tier2 = _metricsService.ComputeTier2Pixel(
                candidateBake.SheetBitmap,
                candidateBake.Config.FrameCount,
                candidateBake.Config.FrameWidth,
                candidateBake.Config.FrameHeight,
                profile.AnchorPoint,
                request.CleanupOptions.AlphaCutoff);

            double tier2Score = _evaluator.ScoreTier2(tier2, objective);
            double totalScore = tier1Score + tier2Score;

            bake = candidateBake;
            return new WalkOptimizationCandidate
            {
                Rank = 0,
                Label = label,
                GaitProfile = profile,
                Tier1Metrics = tier1,
                Tier2Metrics = tier2,
                Tier1Score = Math.Round(tier1Score, 6),
                Tier2Score = Math.Round(tier2Score, 6),
                FidelityPenalty = Math.Round(fidelityPenalty, 6),
                TotalScore = Math.Round(totalScore, 6)
            };
        }
        catch
        {
            candidateBake.Dispose();
            throw;
        }
    }

    private static List<Tier1Entry> SelectDiverseTopK(List<Tier1Entry> sorted, int topK)
    {
        var selected = new List<Tier1Entry>(topK);
        for (int i = 0; (i < sorted.Count) && (selected.Count < topK); i++)
        {
            Tier1Entry candidate = sorted[i];
            bool tooClose = false;
            for (int j = 0; j < selected.Count; j++)
            {
                if (NormalizedDistance(candidate.Vector, selected[j].Vector) < MinCandidateDistance)
                {
                    tooClose = true;
                    break;
                }
            }

            if (!tooClose)
            {
                selected.Add(candidate);
            }
        }

        for (int i = 0; (i < sorted.Count) && (selected.Count < topK); i++)
        {
            if (!selected.Contains(sorted[i]))
            {
                selected.Add(sorted[i]);
            }
        }

        return selected;
    }

    private static double NormalizedDistance(double[] a, double[] b)
    {
        double sqSum = 0.0;
        for (int i = 0; i < a.Length; i++)
        {
            double diff = a[i] - b[i];
            sqSum += diff * diff;
        }

        return Math.Sqrt(sqSum / a.Length);
    }

    private readonly record struct Tier1Entry(
        double[] Vector,
        GaitProfile Profile,
        WalkTier1Metrics Metrics,
        double Fidelity,
        double Score);
}
