using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Abstractions.Allocation;

/// <summary>How a suggestion would change the hours assigned to one member.</summary>
/// <param name="MemberId">The member.</param>
/// <param name="FromHours">Assigned hours now.</param>
/// <param name="ToHours">Assigned hours if the suggestion were applied.</param>
public sealed record MemberHoursChange(MemberId MemberId, decimal FromHours, decimal ToHours);
