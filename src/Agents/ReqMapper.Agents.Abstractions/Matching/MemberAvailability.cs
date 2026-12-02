namespace ReqMapper.Agents.Abstractions.Matching;

/// <summary>What one member can take on: skills, weekly capacity and leave.</summary>
/// <param name="MemberId">The member.</param>
/// <param name="Skills">The skills of the member, with proficiency.</param>
/// <param name="WeeklyCapacity">Hours the member can work in a week.</param>
/// <param name="LeaveHours">Hours the member is away during the project.</param>
public sealed record MemberAvailability(
    MemberId MemberId,
    IReadOnlyList<SkillLevel> Skills,
    decimal WeeklyCapacity,
    decimal LeaveHours);
