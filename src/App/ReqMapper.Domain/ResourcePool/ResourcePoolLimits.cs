namespace ReqMapper.Domain.ResourcePool;

/// <summary>Size limits for team member data.</summary>
public static class ResourcePoolLimits
{
    public const int MaxNameLength = 100;
    public const int MaxSkillNameLength = 60;
    public const int MaxSkillsPerMember = 30;

    /// <summary>Weekly hours take at most this many decimals (37.25 is valid, 37.125 is not).</summary>
    public const int MaxWeeklyCapacityDecimalPlaces = 2;
}
