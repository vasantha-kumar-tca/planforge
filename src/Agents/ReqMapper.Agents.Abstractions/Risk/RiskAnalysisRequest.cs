using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Abstractions.Risk;

/// <summary>What <see cref="IPlanRiskAnalyzer"/> needs to find the gaps and risks of one plan version.</summary>
/// <param name="Input">What the allocator was given: tasks, pool, policy, project length and pins.</param>
/// <param name="Allocation">What the allocator returned for <paramref name="Input"/>.</param>
/// <param name="Policy">The thresholds of the risk rules.</param>
public sealed record RiskAnalysisRequest(AllocationRequest Input, AllocationResult Allocation, RiskPolicy Policy);
