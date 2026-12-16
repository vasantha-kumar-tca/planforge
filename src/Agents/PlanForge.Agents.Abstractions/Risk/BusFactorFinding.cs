using PlanForge.Agents.Abstractions.Matching;

namespace PlanForge.Agents.Abstractions.Risk;

/// <summary>A skill that exactly one qualifying member holds, for the tasks that need it.</summary>
/// <param name="FindingId">The finding id.</param>
/// <param name="SkillKey">The skill key of the skill group (the canonical key of its alias group, or the key itself).</param>
/// <param name="MemberId">The only qualifying member.</param>
/// <param name="TaskIds">The assigned tasks of that skill, in task order.</param>
public sealed record BusFactorFinding(string FindingId, string SkillKey, MemberId MemberId, IReadOnlyList<string> TaskIds);
