namespace ReqMapper.Application.Models.Plans;

/// <summary>How many findings of each kind a plan version has.</summary>
public sealed record RiskSummaryResponse(int UnassignableCount, int OverloadedCount, int BusFactorCount, int BottleneckCount);
