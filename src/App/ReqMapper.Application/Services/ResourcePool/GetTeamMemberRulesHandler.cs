using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Services.ResourcePool;

/// <summary>Reports the capacity policy, the hours decimals limit, the proficiency scale the years range and the team name length.</summary>
public sealed class GetTeamMemberRulesHandler(WeeklyCapacityPolicy capacityPolicy, ExperiencePolicy experiencePolicy)
{
    /// <summary>Synchronous: it reads in-memory values and does no I/O.</summary>
    public TeamMemberRulesResponse Handle() => new(
        capacityPolicy.DefaultHours,
        capacityPolicy.MaximumHours,
        ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces,
        Proficiency.Minimum,
        Proficiency.Maximum,
        YearsOfExperience.Minimum,
        experiencePolicy.MaximumYears,
        ResourcePoolLimits.MaxTeamNameLength);
}
