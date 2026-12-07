using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Abstractions.Risk;

/// <summary>An assigned task that many others depend on, whose holder is a single point of failure.</summary>
/// <param name="FindingId">The finding id.</param>
/// <param name="TaskId">The task.</param>
/// <param name="DependantTaskIds">The tasks that directly depend on it, in task order.</param>
/// <param name="Cause">Why it is a bottleneck.</param>
/// <param name="MemberIds">The only qualified member, or the overloaded assignees.</param>
public sealed record BottleneckFinding(
    string FindingId, string TaskId, IReadOnlyList<string> DependantTaskIds, BottleneckCause Cause, IReadOnlyList<MemberId> MemberIds);
