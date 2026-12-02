using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>Hours of one task given to one member. A split task has several assignments.</summary>
/// <param name="TaskId">The task.</param>
/// <param name="MemberId">The member.</param>
/// <param name="Hours">The hours given to the member.</param>
public sealed record Assignment(string TaskId, MemberId MemberId, decimal Hours);
