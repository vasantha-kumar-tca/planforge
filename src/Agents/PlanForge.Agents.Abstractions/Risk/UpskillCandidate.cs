using PlanForge.Agents.Abstractions.Matching;

namespace PlanForge.Agents.Abstractions.Risk;

/// <summary>A member who could be upskilled for a task: holds the skill below the needed level and has the hours.</summary>
/// <param name="MemberId">The member.</param>
/// <param name="CurrentProficiency">The best proficiency the member holds in the skill or one of its aliases.</param>
/// <param name="FreeHours">The hours the plan has not yet assigned to the member.</param>
public sealed record UpskillCandidate(MemberId MemberId, int CurrentProficiency, decimal FreeHours);
