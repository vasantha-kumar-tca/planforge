using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Abstractions.Risk;

/// <summary>A member whose assigned hours reach the overload threshold.</summary>
/// <param name="FindingId">The finding id.</param>
/// <param name="MemberId">The member.</param>
/// <param name="AssignedHours">The hours assigned to the member.</param>
/// <param name="AvailableHours">The hours the plan may assign to the member.</param>
public sealed record OverloadFinding(string FindingId, MemberId MemberId, decimal AssignedHours, decimal AvailableHours);
