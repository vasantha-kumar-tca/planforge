using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Contracts.Models.Plans;

/// <summary>A plan version with its content, as the repository returns it.</summary>
public sealed record StoredPlanVersion(PlanVersion Version, PlanContent Content);
