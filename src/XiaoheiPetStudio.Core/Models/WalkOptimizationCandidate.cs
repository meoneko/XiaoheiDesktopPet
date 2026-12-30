namespace XiaoheiPetStudio.Models;

/// <summary>
/// A single evaluated walk candidate with its <see cref="GaitProfile"/>, Tier-1 analytic metrics,
/// optional Tier-2 pixel metrics, Fidelity Penalty, and combined objective score.
/// </summary>
public sealed class WalkOptimizationCandidate
{
    public int Rank { get; init; }
    public string Label { get; init; } = string.Empty;
    public GaitProfile GaitProfile { get; init; } = GaitProfile.CreateDefault();
    public WalkTier1Metrics Tier1Metrics { get; init; } = new();
    public WalkTier2Metrics? Tier2Metrics { get; init; }
    public double Tier1Score { get; init; }
    public double Tier2Score { get; init; }
    public double FidelityPenalty { get; init; }
    public double TotalScore { get; init; }
}
