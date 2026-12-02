using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>How much of the time of a member the plan uses.</summary>
/// <param name="MemberId">The member.</param>
/// <param name="AvailableHours">Hours available over the project, after leave.</param>
/// <param name="AssignedHours">Hours assigned by the plan.</param>
public sealed record MemberLoad(MemberId MemberId, decimal AvailableHours, decimal AssignedHours);
