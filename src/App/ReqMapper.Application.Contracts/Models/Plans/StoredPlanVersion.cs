using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Contracts.Models.Plans;

/// <summary>
/// A plan version with its content, as the repository returns it. <paramref name="Commentary"/> is the matcher's
/// verified review of the version, or <see langword="null"/> until one was stored. <paramref name="RiskReview"/> is the risk reviewer's verified explanation of the findings, likewise.
/// </summary>
public sealed record StoredPlanVersion(PlanVersion Version, PlanContent Content, AllocationReview? Commentary = null, RiskReview? RiskReview = null);
