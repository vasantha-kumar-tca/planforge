using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Abstractions.Allocation;

/// <summary>One sentence or two about one task in the allocation.</summary>
/// <param name="TaskId">The task explained.</param>
/// <param name="MemberId">The member the task is assigned to, or <see langword="null"/> when the explanation is about an unassigned task.</param>
/// <param name="Text">The explanation, written by the model. It contains no number other than a task, story or epic id.</param>
public sealed record AllocationExplanation(string TaskId, MemberId? MemberId, string Text);
