namespace ReqMapper.Application.ResourcePool.GetTeamMemberRules;

/// <summary>The limits a team member form needs, so the client holds no copy of them.</summary>
public sealed record TeamMemberRulesResponse(
    decimal DefaultWeeklyCapacityHours,
    decimal MaximumWeeklyCapacityHours,
    int MaximumWeeklyCapacityDecimalPlaces,
    int MinimumProficiency,
    int MaximumProficiency);
