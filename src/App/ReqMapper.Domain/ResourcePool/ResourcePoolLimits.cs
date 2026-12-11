namespace ReqMapper.Domain.ResourcePool;

/// <summary>Size limits for team member data.</summary>
public static class ResourcePoolLimits
{
    public const int MaxNameLength = 100;
    public const int MaxSkillNameLength = 60;
    public const int MaxSkillsPerMember = 30;
    public const int MaxTeamNameLength = 60;

    /// <summary>The most teams one planning run can be scoped to (the pool has no size limit to derive this from).</summary>
    public const int MaxTeamsPerPlanningRun = 50;

    /// <summary>The most members one team can be set to have in a single request.</summary>
    public const int MaxMembersPerTeam = 500;

    /// <summary>Weekly hours take at most this many decimals (37.25 is valid, 37.125 is not).</summary>
    public const int MaxWeeklyCapacityDecimalPlaces = 2;
}
