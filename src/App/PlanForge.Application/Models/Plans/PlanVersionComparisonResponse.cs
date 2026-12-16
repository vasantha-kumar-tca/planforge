namespace PlanForge.Application.Models.Plans;

/// <summary>
/// What changed from one version to another: the tasks whose hours or people differ, the hours per person on each side
/// and the risks that appear or disappear. Every figure is worked out in C#; "from" is the older choice and "to" the
/// other one, in the order the caller asked for.
/// </summary>
public sealed record PlanVersionComparisonResponse(
    Guid FromVersionId,
    int FromNumber,
    Guid ToVersionId,
    int ToNumber,
    IReadOnlyList<TaskChangeResponse> Tasks,
    IReadOnlyList<MemberHoursComparisonResponse> Members,
    IReadOnlyList<RiskChangeResponse> RisksAdded,
    IReadOnlyList<RiskChangeResponse> RisksRemoved);
