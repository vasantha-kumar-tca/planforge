using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Abstractions.Allocation;

/// <summary>
/// A request to give one whole task to one member. A pin is never split: the task goes whole to the member or stays
/// unassigned with a pin reason. A pin is a request, not an assignment; the allocator still decides.
/// </summary>
/// <param name="TaskId">The task to give away.</param>
/// <param name="MemberId">The member who should do it.</param>
public sealed record TaskPin(string TaskId, MemberId MemberId);
