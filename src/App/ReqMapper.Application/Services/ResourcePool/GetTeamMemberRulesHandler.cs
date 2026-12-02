using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Services.ResourcePool;

/// <summary>Reports the capacity policy, the hours decimals limit and the proficiency scale.</summary>
public sealed class GetTeamMemberRulesHandler(WeeklyCapacityPolicy policy)
{
    /// <summary>Synchronous: it reads in-memory values and does no I/O.</summary>
    public TeamMemberRulesResponse Handle() => new(
        policy.DefaultHours,
        policy.MaximumHours,
        ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces,
        Proficiency.Minimum,
        Proficiency.Maximum);
}
