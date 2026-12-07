using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Abstractions.Risk;

/// <summary>A task nobody took.</summary>
/// <param name="FindingId">The finding id, for example <c>R1</c>.</param>
/// <param name="TaskId">The task.</param>
/// <param name="Reason">Why the allocation left it unassigned.</param>
/// <param name="UpskillCandidates">
/// Members the reviewer may name for an Upskill, best first: highest proficiency, then most free hours, then lowest member
/// id. Empty for a pin-caused reason and when nobody qualifies.
/// </param>
public sealed record UnassignableTaskFinding(string FindingId, string TaskId, UnassignedReason Reason, IReadOnlyList<UpskillCandidate> UpskillCandidates);
