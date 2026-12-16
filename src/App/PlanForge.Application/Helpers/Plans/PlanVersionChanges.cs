using PlanForge.Application.Models.Plans;

namespace PlanForge.Application.Helpers.Plans;

/// <summary>What <see cref="PlanVersionComparer"/> found between two versions.</summary>
public sealed record PlanVersionChanges(
    IReadOnlyList<TaskChangeResponse> Tasks,
    IReadOnlyList<MemberHoursComparisonResponse> Members,
    IReadOnlyList<RiskChangeResponse> RisksAdded,
    IReadOnlyList<RiskChangeResponse> RisksRemoved);
