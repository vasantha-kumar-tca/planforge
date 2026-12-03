using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Abstractions.Allocation;

/// <summary>A task that would change hands as a side effect of a suggestion.</summary>
/// <param name="TaskId">The task.</param>
/// <param name="NewMemberId">The member who would hold it afterwards.</param>
public sealed record MovedTask(string TaskId, MemberId NewMemberId);
